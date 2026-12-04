using System.Net;
using HealingHideaway.Core;
using HealingHideaway.Core.Tests;
using HealingHideaway.Data.Entities;
using HealingHideaway.Web.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace HealingHideaway.Web.Tests;

[Collection("WebDatabase")]
public sealed class SiteAdminTests : IAsyncLifetime
{
    private readonly TestDatabaseFixture _dbFixture;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public SiteAdminTests(TestDatabaseFixture dbFixture)
    {
        _dbFixture = dbFixture;
    }

    public async Task InitializeAsync()
    {
        await _dbFixture.ResetTransactionalDataAsync();
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureServices(services =>
            {
                var descriptors = services
                    .Where(d => d.ServiceType == typeof(IDbContextFactory<HhDbContext>)
                             || d.ServiceType == typeof(DbContextOptions<HhDbContext>))
                    .ToList();
                foreach (var d in descriptors)
                {
                    services.Remove(d);
                }

                services.AddDbContextFactory<HhDbContext>(options =>
                    options.UseSqlServer(_dbFixture.ConnectionString));
            });
        });
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
        });
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task SettingsRoute_RedirectsToSiteSearch()
    {
        var resp = await _client.GetAsync("/staff/settings");
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/staff/site/search", resp.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Readiness_ServiceValidation_History_AndPlainTextEncoding_Work()
    {
        Guid staffId;
        await using (var db = _dbFixture.CreateDbContext())
        {
            var staff = new StaffUser
            {
                Email = "lindsey-admin@stafftest.local",
                DisplayName = "Lindsey",
                PasswordHash = StaffAuthService.HashPassword("AdminPass123!"),
            };
            db.StaffUsers.Add(staff);
            await db.SaveChangesAsync();
            staffId = staff.StaffUserId;
        }

        using var scope = _factory.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<SiteAdminService>();
        var menu = scope.ServiceProvider.GetRequiredService<MenuService>();
        var bookings = scope.ServiceProvider.GetRequiredService<BookingService>();

        // 1. Initial readiness: Services, Hours, Home page text, Policies = 4 of 6
        var status = await admin.GetStatusAsync();
        Assert.Equal(6, status.TotalCount);
        Assert.True(status.ReadyCount >= 4);

        var massage = (await menu.GetPublicMenuAsync()).First(s => s.Name == "Massage");
        int massageId = massage.ServiceId;

        // 2. Price validation: rejects $0
        var invalidErr = await admin.SaveServiceAsync(massageId, "Massage", "Desc", true, new Dictionary<short, long> { [60] = 0 }, staffId);
        Assert.NotNull(invalidErr);

        // 3. Price update + booking snapshot preservation
        var okErr = await admin.SaveServiceAsync(massageId, "Massage", "Tailored therapeutic massage.", true, new Dictionary<short, long> { [30] = 4500, [60] = 7500, [90] = 10000 }, staffId);
        Assert.Null(okErr);

        var futureMonday = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(28));
        while (futureMonday.DayOfWeek != DayOfWeek.Monday) futureMonday = futureMonday.AddDays(1);
        var slot = TestDatabaseFixture.Central(futureMonday.Year, futureMonday.Month, futureMonday.Day, 10, 0);

        var booked = await bookings.CreateBookingAsync(
            new CreateBookingInput("Snapshot Client", "5558887777", "snapshot@example.com", massageId, 60, slot),
            "127.0.0.1",
            allowUnpriced: false);
        Assert.True(booked.Succeeded);

        // Wait 20ms and update price + hide service; booking snapshot must keep $75.00 and "Massage"
        await Task.Delay(20);
        await admin.SaveServiceAsync(massageId, "Massage Renamed", "Tailored therapeutic massage.", false, new Dictionary<short, long> { [60] = 10500 }, staffId);

        var publicMenu = await menu.GetPublicMenuAsync();
        Assert.DoesNotContain(publicMenu, s => s.ServiceId == massageId);

        await using (var db = _dbFixture.CreateDbContext())
        {
            var b = await db.Bookings.AsNoTracking().SingleAsync(x => x.BookingId == booked.BookingIdFromTokenOrDb(db));
            Assert.Equal("Massage", b.ServiceName);
            Assert.Equal(7500, b.PriceCents);

            var priceHistoryCount = await db.VPriceHistories.CountAsync(p => p.ServiceId == massageId && p.Minutes == 60);
            Assert.True(priceHistoryCount >= 2);
        }

        // Restore visibility & prices for other tests
        await admin.SaveServiceAsync(massageId, "Massage", "Tailored therapeutic massage, from spot-specific work to full-body relaxation.", true, new Dictionary<short, long> { [30] = 4500, [60] = 7500, [90] = 10000 }, staffId);

        // 4. Plain-text XSS safety: <script> in home eyebrow renders literally encoded
        var homeEdit = await admin.GetHomeEditAsync();
        await admin.SaveHomeContentAsync(homeEdit with { Eyebrow = "<script>alert(1)</script>" }, staffId);
        string homeHtml = await _client.GetStringAsync("/");
        Assert.DoesNotContain("<script>alert(1)</script>", homeHtml);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", homeHtml);
    }

    [Fact]
    public async Task ImageUpload_ValidatesReencodesAndServesWebp()
    {
        Guid staffId;
        await using (var db = _dbFixture.CreateDbContext())
        {
            var staff = new StaffUser
            {
                Email = "lindsey-img@stafftest.local",
                DisplayName = "Lindsey",
                PasswordHash = StaffAuthService.HashPassword("ImgPass123!"),
            };
            db.StaffUsers.Add(staff);
            await db.SaveChangesAsync();
            staffId = staff.StaffUserId;
        }

        using var scope = _factory.Services.CreateScope();
        var images = scope.ServiceProvider.GetRequiredService<ImageService>();

        // Rejects non-image bytes
        var badBytes = await images.UploadAsync("not an image"u8.ToArray(), "Portrait", staffId);
        Assert.False(badBytes.Succeeded);

        // Rejects small PNG (< 1200 px)
        byte[] smallPng = CreateTestPng(400, 500);
        var tooSmall = await images.UploadAsync(smallPng, "Portrait", staffId);
        Assert.False(tooSmall.Succeeded);

        // Accepts 1200x1500 PNG and serves 400.webp with immutable cache
        byte[] validPng = CreateTestPng(1200, 1500);
        var ok = await images.UploadAsync(validPng, "Portrait", staffId);
        Assert.True(ok.Succeeded);
        Assert.NotNull(ok.ImageId);

        var resp = await _client.GetAsync($"/images/{ok.ImageId}/400.webp");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("image/webp", resp.Content.Headers.ContentType?.MediaType);
        Assert.Contains("immutable", resp.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task GoogleTag_AndCsp_OnlyActiveOnHomeAndBookWhenIdSaved()
    {
        Guid staffId;
        await using (var db = _dbFixture.CreateDbContext())
        {
            var staff = new StaffUser
            {
                Email = "lindsey-seo@stafftest.local",
                DisplayName = "Lindsey",
                PasswordHash = StaffAuthService.HashPassword("SeoPass123!"),
            };
            db.StaffUsers.Add(staff);
            await db.SaveChangesAsync();
            staffId = staff.StaffUserId;
        }

        using var scope = _factory.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<SiteAdminService>();

        // Snippet rejected, ID extracted
        var snippetErr = await admin.SaveSiteSettingsAsync("<script src=\"https://www.googletagmanager.com/gtag/js?id=G-ABC1234567\"></script>", null, null, true, staffId);
        Assert.NotNull(snippetErr);
        Assert.Equal("G-ABC1234567", SiteAdminService.TryExtractMeasurementId("<script>gtag('config', 'G-ABC1234567')</script>"));

        // Save valid GA4 ID
        Assert.Null(await admin.SaveSiteSettingsAsync("G-ABC1234567", null, null, true, staffId));

        var homeResp = await _client.GetAsync("/");
        string homeCsp = string.Join(" ", homeResp.Headers.GetValues("Content-Security-Policy"));
        string homeHtml = await homeResp.Content.ReadAsStringAsync();
        Assert.Contains("https://www.googletagmanager.com", homeCsp);
        Assert.Contains("/gtag-init.js", homeHtml);

        var signInResp = await _client.GetAsync("/staff/sign-in");
        string signInCsp = string.Join(" ", signInResp.Headers.GetValues("Content-Security-Policy"));
        Assert.DoesNotContain("googletagmanager.com", signInCsp);

        // Clear ID -> tag removed
        Assert.Null(await admin.SaveSiteSettingsAsync(null, null, null, true, staffId));
        var homeAfterClear = await _client.GetAsync("/");
        Assert.DoesNotContain("googletagmanager.com", string.Join(" ", homeAfterClear.Headers.GetValues("Content-Security-Policy")));
    }

    private static byte[] CreateTestPng(int width, int height)
    {
        using var bmp = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.MediumPurple);
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}

file static class BookingTestExtensions
{
    public static Guid BookingIdFromTokenOrDb(this BookingOutcome outcome, HhDbContext db)
    {
        byte[] hash = BookingService.HashToken(outcome.Token!);
        return db.AppointmentTokens.AsNoTracking().Single(t => t.TokenHash == hash).BookingId;
    }
}
