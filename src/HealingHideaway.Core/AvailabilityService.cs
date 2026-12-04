using HealingHideaway.Data;
using HealingHideaway.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace HealingHideaway.Core;

public sealed record NextOpenSlotDto(DateOnly Date, TimeOnly StartTime, DateTimeOffset StartsAt);

public sealed class AvailabilityService(IDbContextFactory<HhDbContext> dbFactory, TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<MonthDayRow>> GetMonthDaysAsync(
        short year,
        byte month,
        short minutes,
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = CentralClock.Now(timeProvider);
        return await db.GetMonthDaysAsync(year, month, minutes, now, ct);
    }

    public async Task<IReadOnlyList<DaySlotRow>> GetDaySlotsAsync(
        DateOnly date,
        short minutes,
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = CentralClock.Now(timeProvider);
        return await db.GetDaySlotsAsync(date, minutes, now, ct);
    }

    public async Task<IReadOnlyList<NextOpenSlotDto>> GetNextOpenTimesAsync(
        short minutes = 30,
        int count = 3,
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = CentralClock.Now(timeProvider);
        var today = DateOnly.FromDateTime(now.DateTime);

        var results = new List<NextOpenSlotDto>(count);
        for (int offset = 0; offset < 30 && results.Count < count; offset++)
        {
            var date = today.AddDays(offset);
            var slots = await db.GetDaySlotsAsync(date, minutes, now, ct);
            foreach (var slot in slots)
            {
                if (!slot.IsOpen)
                {
                    continue;
                }

                results.Add(new NextOpenSlotDto(date, slot.StartTime, slot.StartsAt));
                if (results.Count >= count)
                {
                    break;
                }
            }
        }

        return results;
    }
}
