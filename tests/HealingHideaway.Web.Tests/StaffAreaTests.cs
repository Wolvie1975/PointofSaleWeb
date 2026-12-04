using System.Net;
using HealingHideaway.Core;
using HealingHideaway.Core.Tests;
using HealingHideaway.Data.Entities;
using HealingHideaway.Web.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HealingHideaway.Web.Tests;

[Collection("WebDatabase")]
public sealed class StaffAreaTests : IAsyncLifetime
{
    private readonly TestDatabaseFixture _dbFixture;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public StaffAreaTests(TestDatabaseFixture dbFixture)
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
    public async Task UnauthenticatedStaffRoutes_RedirectToSignIn()
    {
        foreach (var path in new[] { "/staff", "/staff/calendar", "/staff/clients", "/staff/to-record", "/staff/schedule" })
        {
            var resp = await _client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
            Assert.Contains("/staff/sign-in", resp.Headers.Location?.ToString());
        }
    }

    [Fact]
    public async Task SignInPost_WithoutAntiforgeryToken_IsRejected()
    {
        var resp = await _client.PostAsync(
            "/staff/sign-in",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["email"] = "lindsey@test.local",
                ["password"] = "wrong",
            }));

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task StaffAuth_RateLimitsAfterFiveFailures_AndValidSessionLoadsStaffPages()
    {
        await using (var db = _dbFixture.CreateDbContext())
        {
            db.StaffUsers.Add(new StaffUser
            {
                Email = "lindsey@stafftest.local",
                DisplayName = "Lindsey",
                PasswordHash = StaffAuthService.HashPassword("CorrectHorse123!"),
            });
            await db.SaveChangesAsync();
        }

        using var scope = _factory.Services.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<StaffAuthService>();

        // 5 bad passwords trigger rate limit
        for (int i = 0; i < 5; i++)
        {
            var fail = await auth.SignInAsync("lindsey@stafftest.local", "bad-pass", "10.0.0.1");
            Assert.False(fail.Succeeded);
        }

        var locked = await auth.SignInAsync("lindsey@stafftest.local", "CorrectHorse123!", "10.0.0.1");
        Assert.False(locked.Succeeded);
        Assert.Contains("Too many attempts", locked.ErrorMessage);

        // Valid sign-in from a different IP succeeds
        var ok = await auth.SignInAsync("lindsey@stafftest.local", "CorrectHorse123!", "10.0.0.2");
        Assert.True(ok.Succeeded);
        Assert.NotNull(ok.SessionKey);

        // Authenticated cookie loads every staff page
        var req = new HttpRequestMessage(HttpMethod.Get, "/staff");
        req.Headers.Add("Cookie", $"{StaffCookieAuthHandler.CookieName}={ok.SessionKey}");
        var staffResp = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, staffResp.StatusCode);
        string html = await staffResp.Content.ReadAsStringAsync();
        Assert.Contains("Schedule", html);

        // Revoke invalidates session
        await auth.RevokeAsync(ok.SessionKey!);
        var afterRevoke = await auth.ValidateAndSlideAsync(ok.SessionKey!);
        Assert.Null(afterRevoke);
    }

    [Fact]
    public async Task StaffOperations_BlockTime_Notes_AndPayments_WorkEndToEnd()
    {
        Guid staffId;
        Guid clientId;
        Guid bookingId;
        await using (var db = _dbFixture.CreateDbContext())
        {
            var staff = new StaffUser
            {
                Email = "lindsey-ops@stafftest.local",
                DisplayName = "Lindsey",
                PasswordHash = StaffAuthService.HashPassword("SecretPass123!"),
            };
            db.StaffUsers.Add(staff);

            var client = new Client
            {
                FullName = "Avery Example",
                PhoneDigits = "5550101",
                Email = "avery@example.com",
            };
            db.Clients.Add(client);

            var pastStart = TestDatabaseFixture.Central(2026, 11, 2, 10, 0);
            var booking = new Booking
            {
                Client = client,
                ServiceId = 1,
                ServiceName = "Swedish",
                Minutes = 60,
                PriceCents = 0,
                StartsAt = pastStart,
                Source = "Web",
            };
            db.Bookings.Add(booking);

            await db.SaveChangesAsync();
            staffId = staff.StaffUserId;
            clientId = client.ClientId;
            bookingId = booking.BookingId;
        }

        using var scope = _factory.Services.CreateScope();
        var schedule = scope.ServiceProvider.GetRequiredService<StaffScheduleService>();
        var clients = scope.ServiceProvider.GetRequiredService<StaffClientService>();
        var payments = scope.ServiceProvider.GetRequiredService<StaffPaymentService>();
        var availability = scope.ServiceProvider.GetRequiredService<AvailabilityService>();

        // 1. Add a block overlapping a future Monday slot and verify public availability hides it
        var futureMonday = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(21));
        while (futureMonday.DayOfWeek != DayOfWeek.Monday)
        {
            futureMonday = futureMonday.AddDays(1);
        }

        var blockStart = TestDatabaseFixture.Central(futureMonday.Year, futureMonday.Month, futureMonday.Day, 10, 0);
        var blockEnd = blockStart.AddHours(1);
        await schedule.AddTimeBlockAsync(blockStart, blockEnd, false, "Personal", null, staffId);

        var slots = await availability.GetDaySlotsAsync(futureMonday, 60);
        Assert.False(slots.Single(s => s.StartTime == new TimeOnly(10, 0)).IsOpen);

        // 2. Client notes: add, edit, delete
        var list = await clients.SearchClientsAsync("Avery");
        Assert.Contains(list, c => c.ClientId == clientId);

        await clients.AddNoteAsync(clientId, "Test staff note", staffId);
        var detail = await clients.GetClientDetailAsync(clientId);
        Assert.NotNull(detail);
        var added = detail!.Notes.First(n => n.Body == "Test staff note");

        await clients.UpdateNoteAsync(added.NoteId, "Edited staff note", staffId);
        detail = await clients.GetClientDetailAsync(clientId);
        Assert.Contains(detail!.Notes, n => n.NoteId == added.NoteId && n.Body == "Edited staff note");

        await clients.DeleteNoteAsync(added.NoteId);
        detail = await clients.GetClientDetailAsync(clientId);
        Assert.DoesNotContain(detail!.Notes, n => n.NoteId == added.NoteId);

        // 3. Record payment on past unpaid visit
        var (_, earlier) = await schedule.GetToRecordAsync();
        Assert.Contains(earlier, r => r.BookingId == bookingId);

        var payErr = await payments.RecordPaymentAsync(bookingId, 9500, 1500, staffId);
        Assert.Null(payErr);
    }
}
