using HealingHideaway.Data;
using HealingHideaway.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace HealingHideaway.Core;

public sealed record StaffBookingDto(
    Guid BookingId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    short Minutes,
    string ServiceName,
    long PriceCents,
    string Status,
    string Source,
    Guid ClientId,
    string FullName,
    string? PhoneDigits,
    string? Email,
    long? PaidCents,
    long? TipCents,
    long? TotalCents,
    string PaymentState);

public sealed record TimeBlockDto(
    Guid BlockId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    bool AllDay,
    string Reason,
    string? Note);

public sealed record StaffDayViewDto(
    DateOnly Date,
    WeeklyHourDto? Hours,
    IReadOnlyList<StaffBookingDto> Bookings,
    IReadOnlyList<TimeBlockDto> Blocks,
    StaffBookingDto? UpNext,
    string? UpNextLatestNote,
    int UpNextVisitCount,
    IReadOnlyList<StaffBookingDto> NeedsAttention);

public sealed record StaffCalendarDayDto(
    DateOnly Date,
    bool IsClosed,
    int BookingCount,
    int UnpaidCount,
    bool HasPartialBlock,
    bool HasAllDayBlock);

public sealed record ToRecordRowDto(
    Guid BookingId,
    DateTimeOffset StartsAt,
    short Minutes,
    string ServiceName,
    long PriceCents,
    Guid ClientId,
    string FullName,
    string? PhoneDigits,
    string? Email);

public sealed record ClientSummaryDto(
    Guid ClientId,
    string FullName,
    string? PhoneDigits,
    string? Email,
    int BookingCount,
    int UnpaidCount,
    int NoteCount,
    DateTimeOffset? NextVisit);

public sealed record ClientNoteDto(
    Guid NoteId,
    string Body,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);

public sealed record ClientDetailDto(
    Guid ClientId,
    string FullName,
    string? PhoneDigits,
    string? Email,
    IReadOnlyList<StaffBookingDto> Bookings,
    IReadOnlyList<ClientNoteDto> Notes);

public sealed record ScheduleOverviewDto(
    IReadOnlyList<WeeklyHourDto> Hours,
    short BufferMinutes,
    short StepMinutes,
    int MinNoticeMinutes,
    short? MaxAdvanceDays,
    IReadOnlyList<TimeBlockDto> UpcomingTimeOff);

public sealed class StaffScheduleService(IDbContextFactory<HhDbContext> dbFactory, TimeProvider timeProvider)
{
    public async Task<int> GetToRecordCountAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.VToRecords.AsNoTracking().CountAsync(ct);
    }

    public async Task<(IReadOnlyList<ToRecordRowDto> Today, IReadOnlyList<ToRecordRowDto> Earlier)> GetToRecordAsync(
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var today = CentralClock.Today(timeProvider);
        var rows = await db.VToRecords
            .AsNoTracking()
            .OrderByDescending(r => r.StartsAt)
            .Select(r => new ToRecordRowDto(
                r.BookingId,
                r.StartsAt,
                r.Minutes,
                r.ServiceName,
                r.PriceCents,
                r.ClientId,
                r.FullName,
                r.PhoneDigits,
                r.Email))
            .ToListAsync(ct);

        var todayRows = rows.Where(r => DateOnly.FromDateTime(r.StartsAt.DateTime) == today).ToList();
        var earlierRows = rows.Where(r => DateOnly.FromDateTime(r.StartsAt.DateTime) < today).ToList();
        return (todayRows, earlierRows);
    }

    public async Task<StaffDayViewDto> GetDayViewAsync(DateOnly date, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = CentralClock.Now(timeProvider);
        var dayStart = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), CentralClock.TimeZone.GetUtcOffset(date.ToDateTime(TimeOnly.MinValue)));
        var dayEnd = dayStart.AddDays(1);

        byte isoWeekday = (byte)(((int)date.DayOfWeek + 6) % 7 + 1);
        var hoursRow = await db.WeeklyHours.AsNoTracking().FirstOrDefaultAsync(h => h.IsoWeekday == isoWeekday, ct);
        var hours = hoursRow is null
            ? null
            : new WeeklyHourDto(hoursRow.IsoWeekday, hoursRow.OpensAt, hoursRow.ClosesAt, hoursRow.LunchStart, hoursRow.LunchEnd);

        var bookings = await db.VBookingStaffs
            .AsNoTracking()
            .Where(b => b.StartsAt >= dayStart && b.StartsAt < dayEnd && b.Status == "Booked")
            .OrderBy(b => b.StartsAt)
            .Select(b => ToDto(b))
            .ToListAsync(ct);

        var blocks = await db.TimeBlocks
            .AsNoTracking()
            .Where(k => k.StartsAt < dayEnd && k.EndsAt > dayStart)
            .OrderBy(k => k.StartsAt)
            .Select(k => new TimeBlockDto(k.BlockId, k.StartsAt, k.EndsAt, k.AllDay, k.Reason, k.Note))
            .ToListAsync(ct);

        var upNext = bookings.FirstOrDefault(b => (b.EndsAt) > now);
        string? upNextNote = null;
        int upNextVisitCount = 0;

        if (upNext is not null)
        {
            upNextNote = await db.ClientNotes
                .AsNoTracking()
                .Where(n => n.ClientId == upNext.ClientId)
                .OrderByDescending(n => n.EditedAt ?? n.CreatedAt)
                .Select(n => n.Body)
                .FirstOrDefaultAsync(ct);

            upNextVisitCount = await db.Bookings
                .AsNoTracking()
                .CountAsync(b => b.ClientId == upNext.ClientId && b.Status != "Cancelled", ct);
        }

        var todayDate = DateOnly.FromDateTime(now.DateTime);
        var needsAttention = await db.VBookingStaffs
            .AsNoTracking()
            .Where(b => b.PaymentState == "Unpaid" && b.StartsAt < dayStart && b.StartsAt < new DateTimeOffset(todayDate.ToDateTime(TimeOnly.MinValue), now.Offset))
            .OrderByDescending(b => b.StartsAt)
            .Take(5)
            .Select(b => ToDto(b))
            .ToListAsync(ct);

        return new StaffDayViewDto(date, hours, bookings, blocks, upNext, upNextNote, upNextVisitCount, needsAttention);
    }

    public async Task<IReadOnlyList<StaffCalendarDayDto>> GetMonthSummaryAsync(
        int year,
        int month,
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var first = new DateOnly(year, month, 1);
        int daysInMonth = DateTime.DaysInMonth(year, month);
        var monthStart = new DateTimeOffset(first.ToDateTime(TimeOnly.MinValue), CentralClock.TimeZone.GetUtcOffset(first.ToDateTime(TimeOnly.MinValue)));
        var monthEnd = monthStart.AddMonths(1);

        var openWeekdays = (await db.WeeklyHours.AsNoTracking().Select(h => h.IsoWeekday).ToListAsync(ct)).ToHashSet();

        var bookings = await db.VBookingStaffs
            .AsNoTracking()
            .Where(b => b.StartsAt >= monthStart && b.StartsAt < monthEnd && b.Status == "Booked")
            .Select(b => new { b.StartsAt, b.PaymentState })
            .ToListAsync(ct);

        var blocks = await db.TimeBlocks
            .AsNoTracking()
            .Where(k => k.StartsAt < monthEnd && k.EndsAt > monthStart)
            .Select(k => new { k.StartsAt, k.EndsAt, k.AllDay })
            .ToListAsync(ct);

        var result = new List<StaffCalendarDayDto>(daysInMonth);
        for (int day = 1; day <= daysInMonth; day++)
        {
            var d = new DateOnly(year, month, day);
            byte iso = (byte)(((int)d.DayOfWeek + 6) % 7 + 1);
            var ds = new DateTimeOffset(d.ToDateTime(TimeOnly.MinValue), CentralClock.TimeZone.GetUtcOffset(d.ToDateTime(TimeOnly.MinValue)));
            var de = ds.AddDays(1);

            var dayBookings = bookings.Where(b => b.StartsAt >= ds && b.StartsAt < de).ToList();
            var dayBlocks = blocks.Where(k => k.StartsAt < de && k.EndsAt > ds).ToList();

            result.Add(new StaffCalendarDayDto(
                d,
                !openWeekdays.Contains(iso),
                dayBookings.Count,
                dayBookings.Count(b => b.PaymentState == "Unpaid"),
                dayBlocks.Any(k => !k.AllDay),
                dayBlocks.Any(k => k.AllDay)));
        }

        return result;
    }

    public async Task<IReadOnlyList<string>> FindOverlappingBookingsAsync(
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var overlaps = await db.VBookingStaffs
            .AsNoTracking()
            .Where(b => b.Status == "Booked" && b.StartsAt < endsAt && startsAt < (b.EndsAt ?? b.StartsAt.AddMinutes(b.Minutes)))
            .OrderBy(b => b.StartsAt)
            .Select(b => new { b.FullName, b.StartsAt })
            .ToListAsync(ct);

        return overlaps
            .Select(o => $"Overlaps a booking: {o.FullName} at {o.StartsAt:h:mm tt}. Their booking stays. Contact them if you need to move it.")
            .ToList();
    }

    public async Task AddTimeBlockAsync(
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        bool allDay,
        string reason,
        string? note,
        Guid staffUserId,
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        db.TimeBlocks.Add(new TimeBlock
        {
            StartsAt = startsAt,
            EndsAt = endsAt,
            AllDay = allDay,
            Reason = reason,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            CreatedBy = staffUserId,
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task RemoveTimeBlockAsync(Guid blockId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.TimeBlocks.Where(b => b.BlockId == blockId).ExecuteDeleteAsync(ct);
    }

    public async Task<ScheduleOverviewDto> GetScheduleOverviewAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = CentralClock.Now(timeProvider);

        var hours = await db.WeeklyHours
            .AsNoTracking()
            .OrderBy(h => h.IsoWeekday)
            .Select(h => new WeeklyHourDto(h.IsoWeekday, h.OpensAt, h.ClosesAt, h.LunchStart, h.LunchEnd))
            .ToListAsync(ct);

        var rules = await db.BookingRules.AsNoTracking().FirstAsync(ct);

        var timeOff = await db.TimeBlocks
            .AsNoTracking()
            .Where(k => k.EndsAt > now && (k.AllDay || k.Reason == "TimeOff"))
            .OrderBy(k => k.StartsAt)
            .Select(k => new TimeBlockDto(k.BlockId, k.StartsAt, k.EndsAt, k.AllDay, k.Reason, k.Note))
            .ToListAsync(ct);

        return new ScheduleOverviewDto(
            hours,
            rules.BufferMinutes,
            rules.StepMinutes,
            rules.MinNoticeMinutes,
            rules.MaxAdvanceDays,
            timeOff);
    }

    private static StaffBookingDto ToDto(VBookingStaff b) => new(
        b.BookingId,
        b.StartsAt,
        b.EndsAt ?? b.StartsAt.AddMinutes(b.Minutes),
        b.Minutes,
        b.ServiceName,
        b.PriceCents,
        b.Status,
        b.Source,
        b.ClientId,
        b.FullName,
        b.PhoneDigits,
        b.Email,
        b.PaidCents,
        b.TipCents,
        b.TotalCents,
        b.PaymentState);
}

public sealed class StaffClientService(IDbContextFactory<HhDbContext> dbFactory, TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<ClientSummaryDto>> SearchClientsAsync(string? query, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var q = db.VClientSummaries.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query))
        {
            string term = query.Trim();
            string digits = new string(term.Where(char.IsDigit).ToArray());
            q = q.Where(c =>
                c.FullName.Contains(term) ||
                (c.Email != null && c.Email.Contains(term)) ||
                (digits.Length > 0 && c.PhoneDigits != null && c.PhoneDigits.Contains(digits)));
        }

        return await q
            .OrderBy(c => c.FullName)
            .Select(c => new ClientSummaryDto(
                c.ClientId,
                c.FullName,
                c.PhoneDigits,
                c.Email,
                c.BookingCount ?? 0,
                c.UnpaidCount ?? 0,
                c.NoteCount ?? 0,
                c.NextVisit))
            .ToListAsync(ct);
    }

    public async Task<ClientDetailDto?> GetClientDetailAsync(Guid clientId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var client = await db.Clients.AsNoTracking().FirstOrDefaultAsync(c => c.ClientId == clientId, ct);
        if (client is null)
        {
            return null;
        }

        var bookings = await db.VBookingStaffs
            .AsNoTracking()
            .Where(b => b.ClientId == clientId)
            .OrderByDescending(b => b.StartsAt)
            .Select(b => new StaffBookingDto(
                b.BookingId,
                b.StartsAt,
                b.EndsAt ?? b.StartsAt.AddMinutes(b.Minutes),
                b.Minutes,
                b.ServiceName,
                b.PriceCents,
                b.Status,
                b.Source,
                b.ClientId,
                b.FullName,
                b.PhoneDigits,
                b.Email,
                b.PaidCents,
                b.TipCents,
                b.TotalCents,
                b.PaymentState))
            .ToListAsync(ct);

        var notes = await db.ClientNotes
            .AsNoTracking()
            .Where(n => n.ClientId == clientId)
            .OrderByDescending(n => n.EditedAt ?? n.CreatedAt)
            .Select(n => new ClientNoteDto(n.NoteId, n.Body, n.CreatedAt, n.EditedAt))
            .ToListAsync(ct);

        return new ClientDetailDto(client.ClientId, client.FullName, client.PhoneDigits, client.Email, bookings, notes);
    }

    public async Task AddNoteAsync(Guid clientId, string body, Guid staffUserId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        db.ClientNotes.Add(new ClientNote
        {
            ClientId = clientId,
            Body = body.Trim(),
            CreatedAt = CentralClock.Now(timeProvider),
            CreatedBy = staffUserId,
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task UpdateNoteAsync(Guid noteId, string body, Guid staffUserId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var note = await db.ClientNotes.FirstOrDefaultAsync(n => n.NoteId == noteId, ct);
        if (note is null) return;

        note.Body = body.Trim();
        note.EditedAt = CentralClock.Now(timeProvider);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteNoteAsync(Guid noteId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.ClientNotes.Where(n => n.NoteId == noteId).ExecuteDeleteAsync(ct);
    }
}

public sealed class StaffPaymentService(IDbContextFactory<HhDbContext> dbFactory)
{
    public async Task<BookingSqlError?> RecordPaymentAsync(
        Guid bookingId,
        long paidCents,
        long tipCents,
        Guid recordedBy,
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.RecordPaymentAsync(bookingId, paidCents, tipCents, recordedBy, ct);
    }
}
