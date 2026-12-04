using System.Text.RegularExpressions;
using HealingHideaway.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace HealingHideaway.Core;

public sealed record SectionReadinessDto(string Key, string Title, bool Ready, string Summary, string Href);

public sealed record SiteOverviewStatusDto(int ReadyCount, int TotalCount, IReadOnlyList<SectionReadinessDto> Sections, bool GoogleTagActive);

public sealed record AdminServiceDto(
    int ServiceId,
    string Name,
    string Description,
    bool IsVisible,
    int SortOrder,
    IReadOnlyDictionary<short, long?> PricesByMinutes);

public sealed record BusinessEditDto(
    string BusinessName,
    string TherapistName,
    string? PhoneDigits,
    bool CanText,
    string? Email,
    string? Street,
    string? Unit,
    string? City,
    string? StateCode,
    string? Zip,
    string? GettingHere,
    string? CancellationPolicy,
    string? BeforeVisit);

public sealed record HomeEditDto(
    string Eyebrow,
    string Heading,
    string Intro,
    string? Bio,
    string? Credentials,
    Guid? PhotoImageId,
    string? PhotoAlt,
    Guid? ShareImageId);

public sealed partial class SiteAdminService(
    IDbContextFactory<HhDbContext> dbFactory,
    IMemoryCache cache,
    TimeProvider timeProvider)
{
    public async Task<SiteOverviewStatusDto> GetStatusAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var services = await db.Services.AsNoTracking().Include(s => s.ServiceOptions).Where(s => s.IsVisible).ToListAsync(ct);
        var business = await db.BusinessInfos.AsNoTracking().FirstOrDefaultAsync(ct);
        var hoursCount = await db.WeeklyHours.AsNoTracking().CountAsync(ct);
        var home = await db.HomeContents.AsNoTracking().FirstOrDefaultAsync(ct);
        var settings = await db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct);

        bool allLengthsCovered = new short[] { 30, 60, 90 }
            .All(len => services.Any(s => s.ServiceOptions.Any(o => o.Minutes == len)));
        bool allPricesSet = services.Count > 0 &&
            services.All(s => s.ServiceOptions.All(o => o.PriceCents is > 0));
        bool servicesReady = allLengthsCovered && allPricesSet;

        bool businessReady = business is not null &&
            (!string.IsNullOrWhiteSpace(business.PhoneDigits) || !string.IsNullOrWhiteSpace(business.Email)) &&
            !string.IsNullOrWhiteSpace(business.Street) &&
            !string.IsNullOrWhiteSpace(business.City) &&
            !string.IsNullOrWhiteSpace(business.StateCode) &&
            !string.IsNullOrWhiteSpace(business.Zip);

        bool hoursReady = hoursCount > 0;

        bool aboutReady = home is not null &&
            home.PhotoImageId.HasValue &&
            !string.IsNullOrWhiteSpace(home.PhotoAlt) &&
            !string.IsNullOrWhiteSpace(home.Bio);

        bool homeTextReady = home is not null &&
            !string.IsNullOrWhiteSpace(home.Heading) &&
            !string.IsNullOrWhiteSpace(home.Intro);

        bool policiesReady = business is not null && !string.IsNullOrWhiteSpace(business.CancellationPolicy);

        var sections = new List<SectionReadinessDto>
        {
            new("services", "Services & prices", servicesReady,
                servicesReady ? "All visible treatments and lengths priced." : "Set prices for every offered length.", "/staff/site/services"),
            new("business", "Business details", businessReady,
                businessReady ? "Contact and street address set." : "Add phone/email and street address.", "/staff/site/business"),
            new("hours", "Hours", hoursReady,
                hoursReady ? "Open days configured in Schedule." : "Add open hours in Schedule.", "/staff/schedule"),
            new("about", "About Lindsey", aboutReady,
                aboutReady ? "Photo, description, and bio set." : "Add Lindsey's photo, description, and bio.", "/staff/site/about"),
            new("home", "Home page text", homeTextReady,
                homeTextReady ? "Heading and intro set." : "Add heading and intro text.", "/staff/site/about"),
            new("policies", "Policies", policiesReady,
                policiesReady ? "Cancellation policy set." : "Add your cancellation policy.", "/staff/site/business"),
        };

        int readyCount = sections.Count(s => s.Ready);
        bool tagActive = settings is not null &&
            (!string.IsNullOrWhiteSpace(settings.GoogleTagId) || !string.IsNullOrWhiteSpace(settings.GoogleAdsId));

        return new SiteOverviewStatusDto(readyCount, sections.Count, sections, tagActive);
    }

    public async Task<IReadOnlyList<AdminServiceDto>> GetAllServicesAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var list = await db.Services
            .AsNoTracking()
            .Include(s => s.ServiceOptions)
            .OrderByDescending(s => s.IsVisible)
            .ThenBy(s => s.SortOrder)
            .ThenBy(s => s.ServiceId)
            .ToListAsync(ct);

        return list.Select(s => new AdminServiceDto(
            s.ServiceId,
            s.Name,
            s.Description,
            s.IsVisible,
            s.SortOrder,
            s.ServiceOptions.ToDictionary(o => o.Minutes, o => o.PriceCents)))
            .ToList();
    }

    public async Task<string?> SaveServiceAsync(
        int? serviceId,
        string name,
        string description,
        bool isVisible,
        IReadOnlyDictionary<short, long> pricesByMinutes,
        Guid staffUserId,
        CancellationToken ct = default)
    {
        name = name.Trim();
        description = description.Trim();

        if (string.IsNullOrWhiteSpace(name) || name.Length > 40)
            return "Name is required (max 40 characters).";
        if (description.Length > 120)
            return "Description must be 120 characters or less.";
        if (pricesByMinutes.Count == 0)
            return "Select at least one session length.";
        if (pricesByMinutes.Values.Any(p => p <= 0))
            return "Every offered length needs a price greater than $0.";

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = CentralClock.Now(timeProvider);

        bool duplicateName = await db.Services
            .AnyAsync(s => s.Name.ToLower() == name.ToLower() && (!serviceId.HasValue || s.ServiceId != serviceId.Value), ct);
        if (duplicateName)
            return "Another treatment already has that name.";

        Service entity;
        if (serviceId.HasValue)
        {
            entity = await db.Services.Include(s => s.ServiceOptions).FirstAsync(s => s.ServiceId == serviceId.Value, ct);
            entity.Name = name;
            entity.Description = description;
            entity.IsVisible = isVisible;
            entity.UpdatedAt = now;
            entity.UpdatedBy = staffUserId;

            var toRemove = entity.ServiceOptions.Where(o => !pricesByMinutes.ContainsKey(o.Minutes)).ToList();
            foreach (var r in toRemove)
            {
                db.ServiceOptions.Remove(r);
            }

            foreach (var (mins, price) in pricesByMinutes)
            {
                var existing = entity.ServiceOptions.FirstOrDefault(o => o.Minutes == mins);
                if (existing is null)
                {
                    entity.ServiceOptions.Add(new ServiceOption
                    {
                        Minutes = mins,
                        PriceCents = price,
                        UpdatedAt = now,
                        UpdatedBy = staffUserId,
                    });
                }
                else
                {
                    existing.PriceCents = price;
                    existing.UpdatedAt = now;
                    existing.UpdatedBy = staffUserId;
                }
            }
        }
        else
        {
            int maxSort = await db.Services.Select(s => (int?)s.SortOrder).MaxAsync(ct) ?? 0;
            entity = new Service
            {
                Name = name,
                Description = description,
                IsVisible = isVisible,
                SortOrder = maxSort + 1,
                UpdatedAt = now,
                UpdatedBy = staffUserId,
                ServiceOptions = pricesByMinutes.Select(kv => new ServiceOption
                {
                    Minutes = kv.Key,
                    PriceCents = kv.Value,
                    UpdatedAt = now,
                    UpdatedBy = staffUserId,
                }).ToList(),
            };
            db.Services.Add(entity);
        }

        await db.SaveChangesAsync(ct);
        cache.Remove("public_menu");
        return null;
    }

    public async Task MoveServiceAsync(int serviceId, int delta, Guid staffUserId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var visible = await db.Services
            .Where(s => s.IsVisible)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.ServiceId)
            .ToListAsync(ct);

        int idx = visible.FindIndex(s => s.ServiceId == serviceId);
        int target = idx + delta;
        if (idx < 0 || target < 0 || target >= visible.Count)
        {
            return;
        }

        var now = CentralClock.Now(timeProvider);
        (visible[idx], visible[target]) = (visible[target], visible[idx]);
        for (int i = 0; i < visible.Count; i++)
        {
            visible[i].SortOrder = i + 1;
            visible[i].UpdatedAt = now;
            visible[i].UpdatedBy = staffUserId;
        }

        await db.SaveChangesAsync(ct);
        cache.Remove("public_menu");
    }

    public async Task<BusinessEditDto> GetBusinessEditAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var b = await db.BusinessInfos.AsNoTracking().FirstAsync(ct);
        return new BusinessEditDto(
            b.BusinessName, b.TherapistName, b.PhoneDigits, b.CanText, b.Email,
            b.Street, b.Unit, b.City, b.StateCode, b.Zip,
            b.GettingHere, b.CancellationPolicy, b.BeforeVisit);
    }

    public async Task<string?> SaveBusinessInfoAsync(BusinessEditDto dto, Guid staffUserId, CancellationToken ct = default)
    {
        string? digits = null;
        if (!string.IsNullOrWhiteSpace(dto.PhoneDigits))
        {
            digits = new string(dto.PhoneDigits.Where(char.IsDigit).ToArray());
            if (digits.Length < 7 || digits.Length > 15)
                return "Phone must have 7 to 15 digits.";
        }

        string? email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim();
        if (email is not null && !email.Contains('@'))
            return "Enter a valid email address.";

        string? state = string.IsNullOrWhiteSpace(dto.StateCode) ? null : dto.StateCode.Trim().ToUpperInvariant();
        if (state is not null && !StateRegex().IsMatch(state))
            return "State must be a 2-letter code.";

        string? zip = string.IsNullOrWhiteSpace(dto.Zip) ? null : dto.Zip.Trim();
        if (zip is not null && !ZipRegex().IsMatch(zip))
            return "ZIP must be 5 digits (or 5+4).";

        if (dto.GettingHere?.Length > 300) return "Getting here must be 300 characters or less.";
        if (dto.CancellationPolicy?.Length > 600) return "Cancellation policy must be 600 characters or less.";
        if (dto.BeforeVisit?.Length > 300) return "Before your visit must be 300 characters or less.";

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var b = await db.BusinessInfos.FirstAsync(ct);
        b.BusinessName = string.IsNullOrWhiteSpace(dto.BusinessName) ? "Healing Hideaway" : dto.BusinessName.Trim();
        b.TherapistName = string.IsNullOrWhiteSpace(dto.TherapistName) ? "Lindsey" : dto.TherapistName.Trim();
        b.PhoneDigits = digits;
        b.CanText = dto.CanText;
        b.Email = email;
        b.Street = NullIfBlank(dto.Street);
        b.Unit = NullIfBlank(dto.Unit);
        b.City = NullIfBlank(dto.City);
        b.StateCode = state;
        b.Zip = zip;
        b.GettingHere = NullIfBlank(dto.GettingHere);
        b.CancellationPolicy = NullIfBlank(dto.CancellationPolicy);
        b.BeforeVisit = NullIfBlank(dto.BeforeVisit);
        b.UpdatedAt = CentralClock.Now(timeProvider);
        b.UpdatedBy = staffUserId;

        await db.SaveChangesAsync(ct);
        cache.Remove("site_business_info");
        return null;
    }

    public async Task<HomeEditDto> GetHomeEditAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var h = await db.HomeContents.AsNoTracking().FirstAsync(ct);
        return new HomeEditDto(h.Eyebrow, h.Heading, h.Intro, h.Bio, h.Credentials, h.PhotoImageId, h.PhotoAlt, h.ShareImageId);
    }

    public async Task<string?> SaveHomeContentAsync(HomeEditDto dto, Guid staffUserId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Eyebrow) || dto.Eyebrow.Trim().Length > 60)
            return "Small line above heading is required (max 60 characters).";
        if (string.IsNullOrWhiteSpace(dto.Heading) || dto.Heading.Trim().Length > 60)
            return "Heading is required (max 60 characters).";
        if (string.IsNullOrWhiteSpace(dto.Intro) || dto.Intro.Trim().Length > 240)
            return "Intro is required (max 240 characters).";
        if (dto.Bio?.Length > 600)
            return "Bio must be 600 characters or less.";
        if (dto.Credentials?.Length > 120)
            return "Credentials must be 120 characters or less.";
        if (dto.PhotoImageId.HasValue && string.IsNullOrWhiteSpace(dto.PhotoAlt))
            return "A photo description is required once a photo is set.";

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var h = await db.HomeContents.FirstAsync(ct);
        h.Eyebrow = dto.Eyebrow.Trim();
        h.Heading = dto.Heading.Trim();
        h.Intro = dto.Intro.Trim();
        h.Bio = NullIfBlank(dto.Bio);
        h.Credentials = NullIfBlank(dto.Credentials);
        h.PhotoImageId = dto.PhotoImageId;
        h.PhotoAlt = NullIfBlank(dto.PhotoAlt);
        h.ShareImageId = dto.ShareImageId;
        h.UpdatedAt = CentralClock.Now(timeProvider);
        h.UpdatedBy = staffUserId;

        await db.SaveChangesAsync(ct);
        cache.Remove("site_home_content");
        return null;
    }

    public async Task<string?> SaveSeoPageAsync(string page, string title, string description, Guid staffUserId, CancellationToken ct = default)
    {
        title = title.Trim();
        description = description.Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 60)
            return "Search title is required (max 60 characters).";
        if (string.IsNullOrWhiteSpace(description) || description.Length > 160)
            return "Search description is required (max 160 characters).";

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var s = await db.SeoPages.FirstAsync(x => x.Page == page, ct);
        s.Title = title;
        s.Description = description;
        s.UpdatedAt = CentralClock.Now(timeProvider);
        s.UpdatedBy = staffUserId;

        await db.SaveChangesAsync(ct);
        cache.Remove($"site_seo_{page}");
        return null;
    }

    public async Task<string?> SaveSiteSettingsAsync(
        string? googleTagId,
        string? googleAdsId,
        string? siteVerification,
        bool askConsent,
        Guid staffUserId,
        CancellationToken ct = default)
    {
        googleTagId = NullIfBlank(googleTagId);
        googleAdsId = NullIfBlank(googleAdsId);
        siteVerification = NullIfBlank(siteVerification);

        if (ContainsSnippet(googleTagId) || ContainsSnippet(googleAdsId))
            return "That looks like the whole snippet. Paste just the ID.";
        if (googleTagId is not null && !Ga4Regex().IsMatch(googleTagId))
            return "Google Analytics ID should look like G-XXXXXXXXXX.";
        if (googleAdsId is not null && !AdsRegex().IsMatch(googleAdsId))
            return "Google Ads ID should look like AW-123456789.";

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var s = await db.SiteSettings.FirstAsync(ct);
        s.GoogleTagId = googleTagId;
        s.GoogleAdsId = googleAdsId;
        s.SiteVerification = siteVerification;
        s.AskConsent = askConsent;
        s.UpdatedAt = CentralClock.Now(timeProvider);
        s.UpdatedBy = staffUserId;

        await db.SaveChangesAsync(ct);
        cache.Remove("site_settings");
        return null;
    }

    public static string? TryExtractMeasurementId(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var m = ExtractGa4Regex().Match(raw);
        return m.Success ? m.Value : null;
    }

    private static bool ContainsSnippet(string? val) =>
        val is not null && (val.Contains('<') || val.Contains("gtag(", StringComparison.OrdinalIgnoreCase));

    private static string? NullIfBlank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    [GeneratedRegex("^[A-Z]{2}$")]
    private static partial Regex StateRegex();

    [GeneratedRegex(@"^\d{5}(-\d{4})?$")]
    private static partial Regex ZipRegex();

    [GeneratedRegex("^G-[A-Z0-9]{6,16}$")]
    private static partial Regex Ga4Regex();

    [GeneratedRegex(@"^AW-\d{6,14}$")]
    private static partial Regex AdsRegex();

    [GeneratedRegex(@"G-[A-Z0-9]{6,16}")]
    private static partial Regex ExtractGa4Regex();
}
