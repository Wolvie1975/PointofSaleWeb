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

        // Fixed "now": Friday Jan 15, 2027 at 08:00 Central (> 24h before Mon Jan 18 & Sat Jan 23)
        var now = TestDatabaseFixture.Central(2027, 1, 15, 8, 0);

        // Tuesday Jan 19, 2027 is closed (0 rows)
        var tuesdaySlots = await db.GetDaySlotsAsync(new DateOnly(2027, 1, 19), 60, now);
        Assert.Empty(tuesdaySlots);

        // Monday Jan 18, 2027: 09:00..18:00 for 60 min = 19 candidate starts
        var mondaySlots = await db.GetDaySlotsAsync(new DateOnly(2027, 1, 18), 60, now);
        Assert.Equal(19, mondaySlots.Count);
        Assert.Equal(new TimeOnly(9, 0), mondaySlots[0].StartTime);
        Assert.Equal(new TimeOnly(18, 0), mondaySlots[^1].StartTime);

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

        var now = TestDatabaseFixture.Central(2027, 2, 1, 8, 0);
        var monday = new DateOnly(2027, 2, 8);

        // Book 09:00-10:00 and 14:00-15:00 on Monday Feb 8, 2027
        var b1 = await db.CreateBookingAsync(new CreateBookingRequest(
            "Client One", "5551001", null, 1, 60,
            TestDatabaseFixture.Central(2027, 2, 8, 9, 0),
            "Web", TestDatabaseFixture.RandomTokenHash(), AllowUnpriced: true, Now: now));
        Assert.True(b1.Succeeded);

        var b2 = await db.CreateBookingAsync(new CreateBookingRequest(
            "Client Two", "5551002", null, 1, 60,
            TestDatabaseFixture.Central(2027, 2, 8, 14, 0),
            "Web", TestDatabaseFixture.RandomTokenHash(), AllowUnpriced: true, Now: now));
        Assert.True(b2.Succeeded);

        var slots = (await db.GetDaySlotsAsync(monday, 60, now))
            .ToDictionary(s => s.StartTime, s => s.IsOpen);

        // 09:00-10:00 booking + 15m buffer -> 10:00 unavailable, 10:30 open
        Assert.False(slots[new TimeOnly(10, 0)]);
        Assert.True(slots[new TimeOnly(10, 30)]);

        // Before 14:00-15:00 booking (15m buffer) -> 13:00-14:00 unavailable, 12:30-13:30 open
        Assert.False(slots[new TimeOnly(13, 0)]);
        Assert.True(slots[new TimeOnly(12, 30)]);
    }

    [Fact]
    public async Task Lunch_MinNotice_AndAllDayBlock_Enforced()
    {
        await fixture.ResetTransactionalDataAsync();
        await using var db = fixture.CreateDbContext();

        // Fixed "now": Sunday Feb 14, 2027 at 10:00 Central
        var now = TestDatabaseFixture.Central(2027, 2, 14, 10, 0);
        var monday = new DateOnly(2027, 2, 15); // next day

        var mondaySlots = (await db.GetDaySlotsAsync(monday, 60, now))
            .ToDictionary(s => s.StartTime, s => s.IsOpen);

        // 24-hour notice from Sun 10:00 -> Mon 09:00 and 09:30 unavailable; Mon 10:00 open
        Assert.False(mondaySlots[new TimeOnly(9, 0)]);
        Assert.False(mondaySlots[new TimeOnly(9, 30)]);
        Assert.True(mondaySlots[new TimeOnly(10, 0)]);

        // Lunch 12:00-12:30 -> 11:30 and 12:00 unavailable; 12:30 open
        Assert.False(mondaySlots[new TimeOnly(11, 30)]);
        Assert.False(mondaySlots[new TimeOnly(12, 0)]);
        Assert.True(mondaySlots[new TimeOnly(12, 30)]);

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

        var now = TestDatabaseFixture.Central(2027, 3, 1, 8, 0);
        var slot = TestDatabaseFixture.Central(2027, 3, 8, 10, 0);

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<CreateBookingResult> BookAsync(string name, string phone)
        {
            await using var db = fixture.CreateDbContext();
            await gate.Task;
            return await db.CreateBookingAsync(new CreateBookingRequest(
                name, phone, null, 1, 60, slot,
                "Web", TestDatabaseFixture.RandomTokenHash(), AllowUnpriced: true, Now: now));
        }

        var t1 = BookAsync("Concurrent A", "5552001");
        var t2 = BookAsync("Concurrent B", "5552002");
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

        var now = TestDatabaseFixture.Central(2027, 4, 1, 8, 0);
        var slot = TestDatabaseFixture.Central(2027, 4, 5, 10, 0); // Monday

        // 1. Unpriced treatment (Swedish 60 min has price_cents = NULL) -> 50003 PriceNotSet
        var unpriced = await db.CreateBookingAsync(new CreateBookingRequest(
            "Test Client", "5553001", null, 1, 60, slot,
            "Web", TestDatabaseFixture.RandomTokenHash(), AllowUnpriced: false, Now: now));
        Assert.Equal(BookingSqlError.PriceNotSet, unpriced.Error);

        // 2. Length not offered (Hot stone = service 3, only 90 min; try 60 min) -> 50002 ServiceNotOffered
        var wrongLength = await db.CreateBookingAsync(new CreateBookingRequest(
            "Test Client", "5553001", null, 3, 60, slot,
            "Web", TestDatabaseFixture.RandomTokenHash(), AllowUnpriced: true, Now: now));
        Assert.Equal(BookingSqlError.ServiceNotOffered, wrongLength.Error);

        // 3. Hidden treatment (hide Prenatal = service 4) -> 50002 ServiceNotOffered
        var prenatal = await db.Services.SingleAsync(s => s.ServiceId == 4);
        prenatal.IsVisible = false;
        await db.SaveChangesAsync();

        var hidden = await db.CreateBookingAsync(new CreateBookingRequest(
            "Test Client", "5553001", null, 4, 60, slot,
            "Web", TestDatabaseFixture.RandomTokenHash(), AllowUnpriced: true, Now: now));
        Assert.Equal(BookingSqlError.ServiceNotOffered, hidden.Error);

        // 4. @allow_unpriced = 1 allows the unpriced treatment (Swedish 60 min)
        var allowed = await db.CreateBookingAsync(new CreateBookingRequest(
            "Test Client", "5553001", null, 1, 60, slot,
            "Web", TestDatabaseFixture.RandomTokenHash(), AllowUnpriced: true, Now: now));
        Assert.True(allowed.Succeeded);
    }

    [Fact]
    public async Task RecordPaymentAndEdit_PreservesOldValuesInPaymentHistory()
    {
        await fixture.ResetTransactionalDataAsync();
        await using var db = fixture.CreateDbContext();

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
            "Pay Client", "5554001", null, 1, 60, slot,
            "Web", TestDatabaseFixture.RandomTokenHash(), AllowUnpriced: true, Now: now));
        Assert.True(booking.Succeeded);
        Guid bookingId = booking.BookingId!.Value;

        // First payment: $95.00 + $15.00 tip
        var err1 = await db.RecordPaymentAsync(bookingId, 9500, 1500, staff.StaffUserId);
        Assert.Null(err1);

        // Ensure a distinct DATETIME2(3) tick so SQL Server temporal history keeps the row
        await Task.Delay(20);

        // Edit payment: $95.00 + $20.00 tip
        var err2 = await db.RecordPaymentAsync(bookingId, 9500, 2000, staff.StaffUserId);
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
