using HealingHideaway.Data;
using HealingHideaway.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace HealingHideaway.Core.Tests;

[Collection("Database")]
public sealed class DatabaseIntegrationTests(TestDatabaseFixture fixture)
{
    [Fact]
    public async Task WeeklyHoursAndSessionLengths_MatchRules()
    {
        await fixture.ResetTransactionalDataAsync();
        await using var db = fixture.CreateDbContext();

        // Fixed "now": Friday Jan 15, 2027 at 08:00 Central (> 6h before Mon Jan 18 & Sat Jan 23)
        var now = TestDatabaseFixture.Central(2027, 1, 15, 8, 0);

        // Tuesday Jan 19, 2027 is closed (0 rows)
        var tuesdaySlots = await db.GetDaySlotsAsync(new DateOnly(2027, 1, 19), 60, now);
        Assert.Empty(tuesdaySlots);

        // Monday Jan 18, 2027: 09:00..17:00, 15-min grid, 60-min session -> 09:00..16:00 = 29 starts
        var mondaySlots = await db.GetDaySlotsAsync(new DateOnly(2027, 1, 18), 60, now);
        Assert.Equal(29, mondaySlots.Count);
        Assert.Equal(new TimeOnly(9, 0), mondaySlots[0].StartTime);
        Assert.Equal(new TimeOnly(16, 0), mondaySlots[^1].StartTime);

        // Saturday Jan 23, 2027: 09:00..17:00, 90-min session ends by 17:00 -> last start 15:30
        var saturdaySlots = await db.GetDaySlotsAsync(new DateOnly(2027, 1, 23), 90, now);
        Assert.NotEmpty(saturdaySlots);
        Assert.Equal(new TimeOnly(15, 30), saturdaySlots[^1].StartTime);
    }

    [Fact]
    public async Task BufferBetweenClients_BlocksAdjacentAndLeavesGapOpen()
    {
        await fixture.ResetTransactionalDataAsync();
        await using var db = fixture.CreateDbContext();
        int massageId = await db.Services.Where(s => s.Name == "Massage").Select(s => s.ServiceId).SingleAsync();

        var now = TestDatabaseFixture.Central(2027, 2, 1, 8, 0);
        var monday = new DateOnly(2027, 2, 8);

        // Book 09:00-10:00 and 14:00-15:00 on Monday Feb 8, 2027
        var b1 = await db.CreateBookingAsync(new CreateBookingRequest(
            "Client One", "5551001", "c1@example.com", massageId, 60,
            TestDatabaseFixture.Central(2027, 2, 8, 9, 0),
            "Web", TestDatabaseFixture.RandomTokenHash(), Now: now));
        Assert.True(b1.Succeeded);

        var b2 = await db.CreateBookingAsync(new CreateBookingRequest(
            "Client Two", "5551002", "c2@example.com", massageId, 60,
            TestDatabaseFixture.Central(2027, 2, 8, 14, 0),
            "Web", TestDatabaseFixture.RandomTokenHash(), Now: now));
        Assert.True(b2.Succeeded);

        var slots = (await db.GetDaySlotsAsync(monday, 60, now))
            .ToDictionary(s => s.StartTime, s => s.IsOpen);

        // 09:00-10:00 booking + 15m buffer -> 10:00 unavailable, 10:15 open
        Assert.False(slots[new TimeOnly(10, 0)]);
        Assert.True(slots[new TimeOnly(10, 15)]);

        // Before 14:00-15:00 booking (15m buffer) -> 13:00 unavailable, 12:45 open
        Assert.False(slots[new TimeOnly(13, 0)]);
        Assert.True(slots[new TimeOnly(12, 45)]);
    }

    [Fact]
    public async Task MinNotice6Hours_AndAllDayBlock_Enforced()
    {
        await fixture.ResetTransactionalDataAsync();
        await using var db = fixture.CreateDbContext();

        // Fixed "now": Monday Feb 15, 2027 at 08:00 Central -> 6h notice = 14:00 earliest
        var monday = new DateOnly(2027, 2, 15);
        var now = TestDatabaseFixture.Central(2027, 2, 15, 8, 0);

        var mondaySlots = (await db.GetDaySlotsAsync(monday, 60, now))
            .ToDictionary(s => s.StartTime, s => s.IsOpen);

        Assert.False(mondaySlots[new TimeOnly(9, 0)]);
        Assert.False(mondaySlots[new TimeOnly(13, 45)]);
        Assert.True(mondaySlots[new TimeOnly(14, 0)]);

        // All-day block on Wednesday Feb 17, 2027 -> day_status = 'Full'
        db.TimeBlocks.Add(new TimeBlock
        {
            StartsAt = TestDatabaseFixture.Central(2027, 2, 17, 0, 0),
            EndsAt = TestDatabaseFixture.Central(2027, 2, 18, 0, 0),
            AllDay = true,
            Reason = "Personal",
        });
        await db.SaveChangesAsync();

        var monthDays = await db.GetMonthDaysAsync(2027, 2, 60, now);
        var wednesday = monthDays.Single(d => d.DayDate == new DateOnly(2027, 2, 17));
        Assert.Equal("Full", wednesday.DayStatus);
        Assert.Equal(0, wednesday.OpenCount);
    }

    [Fact]
    public async Task ConcurrentBookingsForSameSlot_ExactlyOneSucceeds()
    {
        await fixture.ResetTransactionalDataAsync();
        int massageId;
        await using (var db = fixture.CreateDbContext())
        {
            massageId = await db.Services.Where(s => s.Name == "Massage").Select(s => s.ServiceId).SingleAsync();
        }

        var now = TestDatabaseFixture.Central(2027, 3, 1, 8, 0);
        var slot = TestDatabaseFixture.Central(2027, 3, 8, 10, 0);

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<CreateBookingResult> BookAsync(string name, string phone, string email)
        {
            await using var db = fixture.CreateDbContext();
            await gate.Task;
            return await db.CreateBookingAsync(new CreateBookingRequest(
                name, phone, email, massageId, 60, slot,
                "Web", TestDatabaseFixture.RandomTokenHash(), Now: now));
        }

        var t1 = BookAsync("Concurrent A", "5552001", "a@example.com");
        var t2 = BookAsync("Concurrent B", "5552002", "b@example.com");
        gate.SetResult();

        var results = await Task.WhenAll(t1, t2);
        Assert.Single(results, r => r.Succeeded);
        Assert.Single(results, r => r.Error == BookingSqlError.SlotTaken);
    }

    [Fact]
    public async Task ServiceVisibility_Length_AndPriceChecks_Enforced()
    {
        await fixture.ResetTransactionalDataAsync();
        await using var db = fixture.CreateDbContext();

        int lymphId = await db.Services.Where(s => s.Name == "Lymphatic Drainage").Select(s => s.ServiceId).SingleAsync();
        int massageId = await db.Services.Where(s => s.Name == "Massage").Select(s => s.ServiceId).SingleAsync();
        var now = TestDatabaseFixture.Central(2027, 4, 1, 8, 0);
        var slot = TestDatabaseFixture.Central(2027, 4, 5, 10, 0); // Monday

        // 1. Length not offered (Lymphatic Drainage is 60/90 only; try 30 min) -> 50002 ServiceNotOffered
        var wrongLength = await db.CreateBookingAsync(new CreateBookingRequest(
            "Test Client", "5553001", "t@example.com", lymphId, 30, slot,
            "Web", TestDatabaseFixture.RandomTokenHash(), Now: now));
        Assert.Equal(BookingSqlError.ServiceNotOffered, wrongLength.Error);

        // 2. Hidden treatment (service 1 Swedish is hidden) -> 50002 ServiceNotOffered
        var hidden = await db.CreateBookingAsync(new CreateBookingRequest(
            "Test Client", "5553001", "t@example.com", 1, 60, slot,
            "Web", TestDatabaseFixture.RandomTokenHash(), Now: now));
        Assert.Equal(BookingSqlError.ServiceNotOffered, hidden.Error);

        // 3. Unpriced option -> 50003 PriceNotSet, and @allow_unpriced = 1 allows it
        var opt = await db.ServiceOptions.SingleAsync(o => o.ServiceId == massageId && o.Minutes == 60);
        long? savedPrice = opt.PriceCents;
        opt.PriceCents = null;
        await db.SaveChangesAsync();

        try
        {
            var unpriced = await db.CreateBookingAsync(new CreateBookingRequest(
                "Test Client", "5553001", "t@example.com", massageId, 60, slot,
                "Web", TestDatabaseFixture.RandomTokenHash(), AllowUnpriced: false, Now: now));
            Assert.Equal(BookingSqlError.PriceNotSet, unpriced.Error);

            var allowed = await db.CreateBookingAsync(new CreateBookingRequest(
                "Test Client", "5553001", "t@example.com", massageId, 60, slot,
                "Web", TestDatabaseFixture.RandomTokenHash(), AllowUnpriced: true, Now: now));
            Assert.True(allowed.Succeeded);
        }
        finally
        {
            opt.PriceCents = savedPrice;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task RecordPaymentAndEdit_PreservesOldValuesInPaymentHistory()
    {
        await fixture.ResetTransactionalDataAsync();
        await using var db = fixture.CreateDbContext();
        int massageId = await db.Services.Where(s => s.Name == "Massage").Select(s => s.ServiceId).SingleAsync();

        var now = TestDatabaseFixture.Central(2027, 5, 1, 8, 0);
        var slot = TestDatabaseFixture.Central(2027, 5, 3, 10, 0); // Monday

        var staff = new StaffUser
        {
            Email = "lindsey@test.local",
            DisplayName = "Lindsey",
            PasswordHash = "hash-placeholder",
        };
        db.StaffUsers.Add(staff);
        await db.SaveChangesAsync();

        var booking = await db.CreateBookingAsync(new CreateBookingRequest(
            "Pay Client", "5554001", "pay@example.com", massageId, 60, slot,
            "Web", TestDatabaseFixture.RandomTokenHash(), Now: now));
        Assert.True(booking.Succeeded);
        Guid bookingId = booking.BookingId!.Value;

        // First payment: $75.00 + $15.00 tip
        var err1 = await db.RecordPaymentAsync(bookingId, 7500, 1500, staff.StaffUserId);
        Assert.Null(err1);

        // Ensure a distinct DATETIME2(3) tick so SQL Server temporal history keeps the row
        await Task.Delay(20);

        // Edit payment: $75.00 + $20.00 tip
        var err2 = await db.RecordPaymentAsync(bookingId, 7500, 2000, staff.StaffUserId);
        Assert.Null(err2);

        var history = await db.VPaymentHistories
            .Where(h => h.BookingId == bookingId)
            .OrderBy(h => h.ChangedAt)
            .ToListAsync();

        Assert.Equal(2, history.Count);
        Assert.Equal(1500, history[0].TipCents);
        Assert.NotNull(history[0].ReplacedAt);
        Assert.Equal(2000, history[1].TipCents);
        Assert.Null(history[1].ReplacedAt);
    }
}
