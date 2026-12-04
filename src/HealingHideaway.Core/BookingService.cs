using System.Security.Cryptography;
using System.Text;
using HealingHideaway.Data;
using HealingHideaway.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace HealingHideaway.Core;

public interface INotifier
{
    Task NotifyBookingConfirmedAsync(
        Guid bookingId,
        string? email,
        string? phoneDigits,
        string serviceName,
        short minutes,
        DateTimeOffset startsAt,
        CancellationToken ct = default);
}

public sealed class ConsoleNotifier(ILogger<ConsoleNotifier> logger) : INotifier
{
    public Task NotifyBookingConfirmedAsync(
        Guid bookingId,
        string? email,
        string? phoneDigits,
        string serviceName,
        short minutes,
        DateTimeOffset startsAt,
        CancellationToken ct = default)
    {
        string target = !string.IsNullOrWhiteSpace(email)
            ? MaskEmail(email)
            : MaskPhone(phoneDigits ?? "");

        logger.LogInformation(
            "Would notify {MaskedTarget}: Booking confirmed {BookingId} ({ServiceName}, {Minutes} min at {StartsAt})",
            target,
            bookingId,
            serviceName,
            minutes,
            startsAt);

        return Task.CompletedTask;
    }

    private static string MaskEmail(string email)
    {
        int at = email.IndexOf('@');
        if (at <= 1)
        {
            return "***";
        }
        return $"{email[0]}***{email[at..]}";
    }

    private static string MaskPhone(string digits) =>
        digits.Length >= 4 ? $"***-***-{digits[^4..]}" : "***";
}

public sealed record CreateBookingInput(
    string ClientName,
    string? Phone,
    string? Email,
    int ServiceId,
    short Minutes,
    DateTimeOffset StartsAt);

public sealed record BookingOutcome(
    bool Succeeded,
    string? Token,
    BookingSqlError? Error,
    string? UserMessage,
    bool RateLimited = false);

public sealed record PublicAppointmentDto(
    Guid BookingId,
    string ServiceName,
    short Minutes,
    long PriceCents,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string? ContactDestination);

public sealed class BookingService(
    IDbContextFactory<HhDbContext> dbFactory,
    IMemoryCache cache,
    INotifier notifier,
    TimeProvider timeProvider,
    ILogger<BookingService> logger)
{
    private const int MaxBookingsPerHourPerIp = 10;

    public async Task<BookingOutcome> CreateBookingAsync(
        CreateBookingInput input,
        string clientIp,
        bool allowUnpriced,
        CancellationToken ct = default)
    {
        if (!CheckRateLimit(clientIp))
        {
            return new BookingOutcome(
                false,
                null,
                null,
                "Too many booking attempts. Please wait a little while and try again.",
                RateLimited: true);
        }

        string name = input.ClientName.Trim();
        string? phoneDigits = NormalizePhone(input.Phone);
        string? email = string.IsNullOrWhiteSpace(input.Email) ? null : input.Email.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            return new BookingOutcome(false, null, null, "Please enter your name.");
        }

        if (phoneDigits is null || email is null || !email.Contains('@'))
        {
            return new BookingOutcome(false, null, BookingSqlError.ContactRequired, "Please enter both a valid phone number and email address.");
        }

        byte[] rawBytes = RandomNumberGenerator.GetBytes(32);
        string token = Base64UrlEncode(rawBytes);
        byte[] tokenHash = HashToken(token);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = CentralClock.Now(timeProvider);

        var result = await db.CreateBookingAsync(
            new CreateBookingRequest(
                name,
                phoneDigits,
                email,
                input.ServiceId,
                input.Minutes,
                input.StartsAt,
                "Web",
                tokenHash,
                allowUnpriced,
                now),
            ct);

        if (!result.Succeeded)
        {
            string message = result.Error switch
            {
                BookingSqlError.SlotTaken or BookingSqlError.SlotBlocked or BookingSqlError.SlotNotOffered
                    => "That time was just taken. Please pick another.",
                BookingSqlError.ServiceNotOffered
                    => "That treatment isn't offered at the chosen length.",
                BookingSqlError.PriceNotSet
                    => "Online booking isn't available for this treatment yet.",
                BookingSqlError.ContactRequired
                    => "Please enter a phone number or an email address.",
                _ => "We couldn't complete your booking. Please try again.",
            };

            return new BookingOutcome(false, null, result.Error, message);
        }

        Guid bookingId = result.BookingId!.Value;
        logger.LogInformation("Booking {BookingId} created via Web", bookingId);

        var serviceName = await db.Services
            .AsNoTracking()
            .Where(s => s.ServiceId == input.ServiceId)
            .Select(s => s.Name)
            .FirstOrDefaultAsync(ct) ?? "Massage";

        await notifier.NotifyBookingConfirmedAsync(
            bookingId, email, phoneDigits, serviceName, input.Minutes, input.StartsAt, ct);

        return new BookingOutcome(true, token, null, null);
    }

    public async Task<PublicAppointmentDto?> GetAppointmentByTokenAsync(string token, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        byte[] tokenHash = HashToken(token);
        var now = CentralClock.Now(timeProvider);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await db.AppointmentTokens
            .AsNoTracking()
            .Where(t => t.TokenHash == tokenHash && t.ExpiresAt > now && t.Booking.Status == "Booked")
            .Select(t => new
            {
                t.Booking.BookingId,
                t.Booking.ServiceName,
                t.Booking.Minutes,
                t.Booking.PriceCents,
                t.Booking.StartsAt,
                t.Booking.EndsAt,
                t.Booking.Client.Email,
                t.Booking.Client.PhoneDigits,
            })
            .FirstOrDefaultAsync(ct);

        if (row is null)
        {
            return null;
        }

        string? destination = !string.IsNullOrWhiteSpace(row.Email)
            ? row.Email
            : row.PhoneDigits;

        return new PublicAppointmentDto(
            row.BookingId,
            row.ServiceName,
            row.Minutes,
            row.PriceCents,
            row.StartsAt,
            row.EndsAt ?? row.StartsAt.AddMinutes(row.Minutes),
            destination);
    }

    private bool CheckRateLimit(string clientIp)
    {
        string key = $"book_rl:{clientIp}";
        int count = cache.GetOrCreate(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
            return 0;
        });

        if (count >= MaxBookingsPerHourPerIp)
        {
            return false;
        }

        cache.Set(key, count + 1, TimeSpan.FromHours(1));
        return true;
    }

    public static string? NormalizePhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return null;
        }

        var digits = new string(phone.Where(char.IsDigit).ToArray());
        return digits.Length >= 7 ? digits : null;
    }

    public static byte[] HashToken(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
