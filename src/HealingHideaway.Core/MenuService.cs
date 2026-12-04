using HealingHideaway.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace HealingHideaway.Core;

public sealed record ServiceOptionDto(short Minutes, long? PriceCents);

public sealed record PublicServiceDto(
    int ServiceId,
    string Name,
    string Description,
    int SortOrder,
    IReadOnlyList<ServiceOptionDto> Options);

public sealed class MenuService(IDbContextFactory<HhDbContext> dbFactory, IMemoryCache cache)
{
    private const string CacheKey = "public_menu";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(60);

    public async Task<IReadOnlyList<PublicServiceDto>> GetPublicMenuAsync(CancellationToken ct = default)
    {
        if (cache.TryGetValue(CacheKey, out IReadOnlyList<PublicServiceDto>? cached) && cached is not null)
        {
            return cached;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var rows = await db.VServiceMenus
            .AsNoTracking()
            .OrderBy(r => r.SortOrder)
            .ThenBy(r => r.Minutes)
            .ToListAsync(ct);

        var menu = rows
            .GroupBy(r => new { r.ServiceId, r.Name, r.Description, r.SortOrder })
            .OrderBy(g => g.Key.SortOrder)
            .Select(g => new PublicServiceDto(
                g.Key.ServiceId,
                g.Key.Name,
                g.Key.Description,
                g.Key.SortOrder,
                g.Select(x => new ServiceOptionDto(x.Minutes, x.PriceCents))
                    .OrderBy(o => o.Minutes)
                    .ToList()))
            .ToList();

        cache.Set(CacheKey, (IReadOnlyList<PublicServiceDto>)menu, CacheDuration);
        return menu;
    }

    public static string FormatPrice(long? priceCents)
    {
        if (!priceCents.HasValue)
        {
            return "[PRICE]";
        }

        long dollars = priceCents.Value / 100;
        long cents = Math.Abs(priceCents.Value % 100);
        return cents == 0 ? $"${dollars}" : $"${dollars}.{cents:00}";
    }

    public static string FormatFromPrice(IEnumerable<ServiceOptionDto> options)
    {
        var priced = options.Where(o => o.PriceCents.HasValue).Select(o => o.PriceCents!.Value).ToList();
        if (priced.Count == 0)
        {
            return options.Count() > 1 ? "from [PRICE]" : "[PRICE]";
        }

        var min = priced.Min();
        return priced.Count > 1 ? $"from {FormatPrice(min)}" : FormatPrice(min);
    }

    public void Invalidate() => cache.Remove(CacheKey);
}
