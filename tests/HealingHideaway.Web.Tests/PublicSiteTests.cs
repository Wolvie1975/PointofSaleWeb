using System.Net;
using HealingHideaway.Core;
using HealingHideaway.Core.Tests;
using HealingHideaway.Data.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HealingHideaway.Web.Tests;

public sealed class IcsGeneratorTests
{
    [Fact]
    public void BuildIcs_UsesCrlf_EscapesSpecialChars_AndHasTwoHourReminder()
    {
        var startsAt = TestDatabaseFixture.Central(2027, 6, 7, 10, 30);
        var endsAt = startsAt.AddMinutes(60);
        var bookingId = Guid.Parse("11111111-2222-3333-4444-555555555555");

        string ics = IcsGenerator.BuildIcs(
            bookingId,
            "Deep tissue, warm; test",
            60,
            startsAt,
            endsAt,
            "Lindsey",
            "123 Main St, Suite 2; Austin\\TX",
            DateTimeOffset.UtcNow);

        Assert.Contains("\r\n", ics);
        Assert.DoesNotContain("\n", ics.Replace("\r\n", ""));
        Assert.Contains("TRIGGER:-PT2H\r\n", ics);
        Assert.Contains($"UID:{bookingId:D}@healinghideaway\r\n", ics);
        Assert.Contains(@"SUMMARY:Deep tissue\, warm\; test massage (60 min) — Healing Hideaway", ics);
        Assert.Contains(@"LOCATION:123 Main St\, Suite 2\; Austin\\TX", ics);
    }
}

[CollectionDefinition("WebDatabase")]
public sealed class WebDatabaseCollection : ICollectionFixture<TestDatabaseFixture>;

[Collection("WebDatabase")]
public sealed class PublicSiteTests : IAsyncLifetime
{
    private readonly TestDatabaseFixture _dbFixture;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public PublicSiteTests(TestDatabaseFixture dbFixture)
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
    public async Task HomeAndBook_ReturnSeoHtml_AndNoPrivateData()
    {
        // Add a private block to verify its reason never leaks
        await using (var db = _dbFixture.CreateDbContext())
        {
            db.TimeBlocks.Add(new TimeBlock
            {
                StartsAt = TestDatabaseFixture.Central(2027, 7, 5, 10, 0),
                EndsAt = TestDatabaseFixture.Central(2027, 7, 5, 12, 0),
                AllDay = false,
                Reason = "Personal",
            });
            await db.SaveChangesAsync();
        }

        foreach (var path in new[] { "/", "/book" })
        {
            var resp = await _client.GetAsync(path);
            string html = await resp.Content.ReadAsStringAsync();
            Assert.True(resp.StatusCode == HttpStatusCode.OK, $"{path} returned {resp.StatusCode}: {html[..Math.Min(html.Length, 1200)]}");
            Assert.Equal("nosniff", resp.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Equal("same-origin", resp.Headers.GetValues("Referrer-Policy").Single());
            Assert.True(resp.Headers.Contains("Content-Security-Policy"));
            Assert.Contains("<title>", html);
            Assert.Contains("<meta name=\"description\"", html);
            Assert.Contains("<link rel=\"canonical\"", html);

            // Privacy: sample clients and block reasons must never appear on public pages
            Assert.DoesNotContain("Avery Example", html);
            Assert.DoesNotContain("Jordan Sample", html);
            Assert.DoesNotContain("Riley Test", html);
            Assert.DoesNotContain("5550101", html);
            Assert.DoesNotContain("Personal", html);
        }

        string homeHtml = await _client.GetStringAsync("/");
        int bodyIdx = homeHtml.IndexOf("<body", StringComparison.OrdinalIgnoreCase);
        string bodySample = bodyIdx >= 0 ? homeHtml[bodyIdx..Math.Min(homeHtml.Length, bodyIdx + 800)] : homeHtml;
        Assert.True(homeHtml.Contains("application/ld+json"), $"Missing JSON-LD in body: {bodySample}");
        Assert.Contains("HealthAndBeautyBusiness", homeHtml);
    }

    [Fact]
    public async Task UnknownAppointmentToken_Returns404AndNoIndex()
    {
        var resp = await _client.GetAsync("/appointment/unknown-token-123");
        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        Assert.Equal("noindex, nofollow", resp.Headers.GetValues("X-Robots-Tag").Single());

        string html = await resp.Content.ReadAsStringAsync();
        Assert.Contains("This link has expired", html);
    }

    [Fact]
    public async Task RobotsAndSitemap_ReturnExpectedContent()
    {
        var robots = await _client.GetStringAsync("/robots.txt");
        Assert.Contains("Disallow: /staff", robots);
        Assert.Contains("Disallow: /booked/", robots);
        Assert.Contains("Disallow: /appointment/", robots);

        var sitemap = await _client.GetStringAsync("/sitemap.xml");
        Assert.Contains("/book</loc>", sitemap);
        Assert.DoesNotContain("/staff", sitemap);
    }

    [Fact]
    public async Task ValidBookingToken_RendersAppointmentWithoutClientName_AndServesIcs()
    {
        using var scope = _factory.Services.CreateScope();
        var bookings = scope.ServiceProvider.GetRequiredService<BookingService>();
        var menu = scope.ServiceProvider.GetRequiredService<MenuService>();
        int massageId = (await menu.GetPublicMenuAsync()).First(s => s.Name == "Massage").ServiceId;

        var futureMonday = DateTime.UtcNow.Date.AddDays(14);
        while (futureMonday.DayOfWeek != DayOfWeek.Monday)
        {
            futureMonday = futureMonday.AddDays(1);
        }

        var slot = TestDatabaseFixture.Central(futureMonday.Year, futureMonday.Month, futureMonday.Day, 10, 0);
        var outcome = await bookings.CreateBookingAsync(
            new CreateBookingInput("Secret Client Name", "5559998888", "secret@example.com", massageId, 60, slot),
            "127.0.0.1",
            allowUnpriced: false);

        Assert.True(outcome.Succeeded);
        string token = outcome.Token!;

        var apptResp = await _client.GetAsync($"/appointment/{token}");
        Assert.Equal(HttpStatusCode.OK, apptResp.StatusCode);
        string apptHtml = await apptResp.Content.ReadAsStringAsync();
        Assert.Contains("Your appointment", apptHtml);
        Assert.DoesNotContain("Secret Client Name", apptHtml);

        var icsResp = await _client.GetAsync($"/appointment/{token}.ics");
        Assert.Equal(HttpStatusCode.OK, icsResp.StatusCode);
        Assert.Equal("no-store", icsResp.Headers.CacheControl?.ToString());
        string ics = await icsResp.Content.ReadAsStringAsync();
        Assert.Contains("BEGIN:VCALENDAR\r\n", ics);
        Assert.Contains("TRIGGER:-PT2H\r\n", ics);
    }
}
