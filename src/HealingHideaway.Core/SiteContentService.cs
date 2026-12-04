using HealingHideaway.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace HealingHideaway.Core;

public sealed record BusinessInfoDto(
    string BusinessName,
    string TherapistName,
    string Address,
    string Phone,
    string Email,
    bool CanText,
    string DirectionsUrl,
    string GettingHere,
    string CancellationPolicy,
    bool HasRealAddress,
    bool HasRealPhone,
    bool HasRealEmail);

public sealed record HomeContentDto(
    string Eyebrow,
    string Heading,
    string Intro,
    string Bio,
    string PhotoAlt,
    Guid? PhotoImageId,
    Guid? ShareImageId,
    bool HasRealBio);

public sealed record WeeklyHourDto(
    byte IsoWeekday,
    TimeOnly OpensAt,
    TimeOnly ClosesAt,
    TimeOnly? LunchStart,
    TimeOnly? LunchEnd);

public sealed record SeoPageDto(string Page, string Title, string Description);

public sealed record SiteSettingsDto(
    string? GoogleTagId,
    string? GoogleAdsId,
    string? SiteVerification,
    bool AskConsent);

public sealed class SiteContentService(IDbContextFactory<HhDbContext> dbFactory, IMemoryCache cache)
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(60);

    public async Task<BusinessInfoDto> GetBusinessInfoAsync(CancellationToken ct = default)
    {
        return (await cache.GetOrCreateAsync("site_business_info", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            var b = await db.BusinessInfos.AsNoTracking().FirstOrDefaultAsync(ct);
            if (b is null)
            {
                return new BusinessInfoDto("Healing Hideaway", "Lindsey", "[ADDRESS]", "[PHONE]", "[EMAIL]", true, "", "", "", false, false, false);
            }

            string cityLine = string.Join(", ", new[] { b.City, $"{b.StateCode} {b.Zip}".Trim() }
                .Where(s => !string.IsNullOrWhiteSpace(s)));
            string addr = string.IsNullOrWhiteSpace(b.Street)
                ? "[ADDRESS]"
                : string.Join(", ", new[] { b.Street, b.Unit, cityLine }
                    .Where(s => !string.IsNullOrWhiteSpace(s)));

            string phone = string.IsNullOrWhiteSpace(b.PhoneDigits) ? "[PHONE]" : FormatPhone(b.PhoneDigits);
            string email = string.IsNullOrWhiteSpace(b.Email) ? "[EMAIL]" : b.Email;
            string directionsUrl = string.IsNullOrWhiteSpace(b.Street)
                ? ""
                : $"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString(addr)}";

            return new BusinessInfoDto(
                b.BusinessName,
                b.TherapistName,
                addr,
                phone,
                email,
                b.CanText,
                directionsUrl,
                b.GettingHere ?? "",
                b.CancellationPolicy ?? "",
                !string.IsNullOrWhiteSpace(b.Street),
                !string.IsNullOrWhiteSpace(b.PhoneDigits),
                !string.IsNullOrWhiteSpace(b.Email));
        }))!;
    }

    public async Task<HomeContentDto> GetHomeContentAsync(CancellationToken ct = default)
    {
        return (await cache.GetOrCreateAsync("site_home_content", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            var h = await db.HomeContents.AsNoTracking().FirstOrDefaultAsync(ct);
            if (h is null)
            {
                return new HomeContentDto(
                    "Massage therapy with Lindsey",
                    "Take a breath.\nWe’ll take it from here.",
                    "A quiet room, one therapist, and a massage shaped around you. Book online in about a minute.",
                    "[BIO: a few sentences about Lindsey’s training, approach and what clients can expect.]",
                    "Photo of Lindsey (placeholder)",
                    null,
                    null,
                    false);
            }

            bool hasBio = !string.IsNullOrWhiteSpace(h.Bio);
            return new HomeContentDto(
                h.Eyebrow,
                h.Heading,
                h.Intro,
                hasBio ? h.Bio! : "[BIO: a few sentences about Lindsey’s training, approach and what clients can expect.]",
                string.IsNullOrWhiteSpace(h.PhotoAlt) ? "Photo of Lindsey (placeholder)" : h.PhotoAlt!,
                h.PhotoImageId,
                h.ShareImageId,
                hasBio);
        }))!;
    }

    public async Task<IReadOnlyList<WeeklyHourDto>> GetWeeklyHoursAsync(CancellationToken ct = default)
    {
        return (await cache.GetOrCreateAsync("site_weekly_hours", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            var rows = await db.WeeklyHours.AsNoTracking().OrderBy(x => x.IsoWeekday).ToListAsync(ct);
            return (IReadOnlyList<WeeklyHourDto>)rows
                .Select(x => new WeeklyHourDto(x.IsoWeekday, x.OpensAt, x.ClosesAt, x.LunchStart, x.LunchEnd))
                .ToList();
        }))!;
    }

    public async Task<SeoPageDto> GetSeoPageAsync(string page, CancellationToken ct = default)
    {
        return (await cache.GetOrCreateAsync($"site_seo_{page}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            var s = await db.SeoPages.AsNoTracking().FirstOrDefaultAsync(x => x.Page == page, ct);
            return s is null
                ? new SeoPageDto(page, "Healing Hideaway", "Massage therapy with Lindsey at Healing Hideaway.")
                : new SeoPageDto(s.Page, s.Title, s.Description);
        }))!;
    }

    public async Task<SiteSettingsDto> GetSiteSettingsAsync(CancellationToken ct = default)
    {
        return (await cache.GetOrCreateAsync("site_settings", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            var s = await db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct);
            return s is null
                ? new SiteSettingsDto(null, null, null, true)
                : new SiteSettingsDto(s.GoogleTagId, s.GoogleAdsId, s.SiteVerification, s.AskConsent);
        }))!;
    }

    private static string FormatPhone(string digits)
    {
        var d = new string(digits.Where(char.IsDigit).ToArray());
        return d.Length == 10 ? $"({d[..3]}) {d[3..6]}-{d[6..]}" : digits;
    }
}
