using System.Data;
using HealingHideaway.Data.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HealingHideaway.Data;

public enum BookingSqlError
{
    SlotTaken = 50001,
    ServiceNotOffered = 50002,
    PriceNotSet = 50003,
    SlotBlocked = 50004,
    ContactRequired = 50005,
    BookingRulesMissing = 50006,
    SlotNotOffered = 50007,
    BookingNotFound = 50010,
    InvalidPayment = 50011,
}

public sealed record DaySlotRow(
    TimeOnly StartTime,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    bool IsOpen);

public sealed record MonthDayRow(
    DateOnly DayDate,
    string DayStatus,
    int OpenCount);

public sealed record CreateBookingRequest(
    string ClientName,
    string? PhoneDigits,
    string? Email,
    int ServiceId,
    short Minutes,
    DateTimeOffset StartsAt,
    string Source,
    byte[] TokenHash,
    bool AllowUnpriced = false,
    DateTimeOffset? Now = null);

public sealed record CreateBookingResult(Guid? BookingId, BookingSqlError? Error)
{
    public bool Succeeded => BookingId.HasValue && Error is null;
}

public static class HhDbProcedures
{
    public static async Task<IReadOnlyList<DaySlotRow>> GetDaySlotsAsync(
        this HhDbContext db,
        DateOnly date,
        short minutes,
        DateTimeOffset now,
        CancellationToken ct = default)
    {
        return await db.Database
            .SqlQueryRaw<DaySlotRow>(
                """
                SELECT start_time AS StartTime,
                       starts_at  AS StartsAt,
                       ends_at    AS EndsAt,
                       is_open    AS IsOpen
                FROM hh.fn_day_slots(@date, @minutes, @now)
                ORDER BY start_time
                """,
                new SqlParameter("@date", SqlDbType.Date) { Value = date.ToDateTime(TimeOnly.MinValue) },
                new SqlParameter("@minutes", SqlDbType.SmallInt) { Value = minutes },
                new SqlParameter("@now", SqlDbType.DateTimeOffset, 0) { Value = now })
            .ToListAsync(ct);
    }

    public static async Task<IReadOnlyList<MonthDayRow>> GetMonthDaysAsync(
        this HhDbContext db,
        short year,
        byte month,
        short minutes,
        DateTimeOffset now,
        CancellationToken ct = default)
    {
        return await db.Database
            .SqlQueryRaw<MonthDayRow>(
                """
                SELECT day_date   AS DayDate,
                       day_status AS DayStatus,
                       open_count AS OpenCount
                FROM hh.fn_month_days(@year, @month, @minutes, @now)
                ORDER BY day_date
                """,
                new SqlParameter("@year", SqlDbType.SmallInt) { Value = year },
                new SqlParameter("@month", SqlDbType.TinyInt) { Value = month },
                new SqlParameter("@minutes", SqlDbType.SmallInt) { Value = minutes },
                new SqlParameter("@now", SqlDbType.DateTimeOffset, 0) { Value = now })
            .ToListAsync(ct);
    }

    public static async Task<CreateBookingResult> CreateBookingAsync(
        this HhDbContext db,
        CreateBookingRequest request,
        CancellationToken ct = default)
    {
        var bookingIdParam = new SqlParameter("@booking_id", SqlDbType.UniqueIdentifier)
        {
            Direction = ParameterDirection.Output,
        };

        try
        {
            await db.Database.ExecuteSqlRawAsync(
                """
                EXEC hh.usp_create_booking
                    @client_name    = @client_name,
                    @phone_digits   = @phone_digits,
                    @email          = @email,
                    @service_id     = @service_id,
                    @minutes        = @minutes,
                    @starts_at      = @starts_at,
                    @source         = @source,
                    @token_hash     = @token_hash,
                    @allow_unpriced = @allow_unpriced,
                    @now            = @now,
                    @booking_id     = @booking_id OUTPUT
                """,
                [
                    new SqlParameter("@client_name", SqlDbType.NVarChar, 100) { Value = request.ClientName },
                    new SqlParameter("@phone_digits", SqlDbType.VarChar, 15) { Value = (object?)request.PhoneDigits ?? DBNull.Value },
                    new SqlParameter("@email", SqlDbType.NVarChar, 254) { Value = (object?)request.Email ?? DBNull.Value },
                    new SqlParameter("@service_id", SqlDbType.Int) { Value = request.ServiceId },
                    new SqlParameter("@minutes", SqlDbType.SmallInt) { Value = request.Minutes },
                    new SqlParameter("@starts_at", SqlDbType.DateTimeOffset, 0) { Value = request.StartsAt },
                    new SqlParameter("@source", SqlDbType.VarChar, 5) { Value = request.Source },
                    new SqlParameter("@token_hash", SqlDbType.Binary, 32) { Value = request.TokenHash },
                    new SqlParameter("@allow_unpriced", SqlDbType.Bit) { Value = request.AllowUnpriced },
                    new SqlParameter("@now", SqlDbType.DateTimeOffset, 0) { Value = (object?)request.Now ?? DBNull.Value },
                    bookingIdParam,
                ],
                ct);

            return new CreateBookingResult((Guid)bookingIdParam.Value, null);
        }
        catch (SqlException ex) when (Enum.IsDefined(typeof(BookingSqlError), ex.Number))
        {
            return new CreateBookingResult(null, (BookingSqlError)ex.Number);
        }
    }

    public static async Task<BookingSqlError?> RecordPaymentAsync(
        this HhDbContext db,
        Guid bookingId,
        long paidCents,
        long tipCents,
        Guid recordedBy,
        CancellationToken ct = default)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                """
                EXEC hh.usp_record_payment
                    @booking_id  = @booking_id,
                    @paid_cents  = @paid_cents,
                    @tip_cents   = @tip_cents,
                    @recorded_by = @recorded_by
                """,
                [
                    new SqlParameter("@booking_id", SqlDbType.UniqueIdentifier) { Value = bookingId },
                    new SqlParameter("@paid_cents", SqlDbType.BigInt) { Value = paidCents },
                    new SqlParameter("@tip_cents", SqlDbType.BigInt) { Value = tipCents },
                    new SqlParameter("@recorded_by", SqlDbType.UniqueIdentifier) { Value = recordedBy },
                ],
                ct);

            return null;
        }
        catch (SqlException ex) when (Enum.IsDefined(typeof(BookingSqlError), ex.Number))
        {
            return (BookingSqlError)ex.Number;
        }
    }

    public static async Task PurgeExpiredAsync(this HhDbContext db, CancellationToken ct = default)
    {
        await db.Database.ExecuteSqlRawAsync("EXEC hh.usp_purge_expired", ct);
    }
}
