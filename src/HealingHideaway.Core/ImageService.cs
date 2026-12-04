using HealingHideaway.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SkiaSharp;

namespace HealingHideaway.Core;

public sealed record ImageUploadResult(bool Succeeded, Guid? ImageId, string? ErrorMessage);

public sealed class ImageService(
    IDbContextFactory<HhDbContext> dbFactory,
    IMemoryCache cache,
    TimeProvider timeProvider)
{
    public const long MaxUploadBytes = 10 * 1024 * 1024;
    private const int MaxUploadsPerHour = 20;

    public async Task<ImageUploadResult> UploadAsync(
        byte[] rawBytes,
        string purpose,
        Guid staffUserId,
        CancellationToken ct = default)
    {
        if (!CheckRateLimit(staffUserId))
        {
            return new ImageUploadResult(false, null, "Too many image uploads this hour. Please wait a bit.");
        }

        if (rawBytes.Length == 0 || rawBytes.Length > MaxUploadBytes)
        {
            return new ImageUploadResult(false, null, "Image must be 10 MB or smaller.");
        }

        if (!IsJpegOrPng(rawBytes))
        {
            return new ImageUploadResult(false, null, "Please upload a JPEG or PNG image.");
        }

        using var decoded = SKBitmap.Decode(rawBytes);
        if (decoded is null)
        {
            return new ImageUploadResult(false, null, "Could not read that image file.");
        }

        if (Math.Max(decoded.Width, decoded.Height) < 1200)
        {
            return new ImageUploadResult(false, null, "Image must be at least 1200 px on the long side.");
        }

        var variants = new List<(short Width, short Height, byte[] WebpBytes)>();
        if (string.Equals(purpose, "Share", StringComparison.OrdinalIgnoreCase))
        {
            variants.Add((1200, 630, EncodeCroppedWebp(decoded, 1200, 630)));
        }
        else
        {
            foreach (short w in new short[] { 400, 800, 1200 })
            {
                short h = (short)(w * 5 / 4);
                variants.Add((w, h, EncodeCroppedWebp(decoded, w, h)));
            }
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var image = new Image
        {
            Purpose = purpose,
            SourceWidth = (short)decoded.Width,
            SourceHeight = (short)decoded.Height,
            CreatedAt = CentralClock.Now(timeProvider),
            CreatedBy = staffUserId,
            ImageVariants = variants.Select(v => new ImageVariant
            {
                Width = v.Width,
                Height = v.Height,
                Webp = v.WebpBytes,
            }).ToList(),
        };

        db.Images.Add(image);
        await db.SaveChangesAsync(ct);

        return new ImageUploadResult(true, image.ImageId, null);
    }

    public async Task<byte[]?> GetVariantAsync(Guid imageId, short width, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.ImageVariants
            .AsNoTracking()
            .Where(v => v.ImageId == imageId && v.Width == width)
            .Select(v => v.Webp)
            .FirstOrDefaultAsync(ct);
    }

    private bool CheckRateLimit(Guid staffUserId)
    {
        string key = $"img_rl:{staffUserId}";
        int count = cache.GetOrCreate(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
            return 0;
        });

        if (count >= MaxUploadsPerHour) return false;
        cache.Set(key, count + 1, TimeSpan.FromHours(1));
        return true;
    }

    private static bool IsJpegOrPng(ReadOnlySpan<byte> bytes) =>
        (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) ||
        (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47);

    private static byte[] EncodeCroppedWebp(SKBitmap source, int targetWidth, int targetHeight)
    {
        float srcAspect = (float)source.Width / source.Height;
        float dstAspect = (float)targetWidth / targetHeight;

        int cropW, cropH, cropX, cropY;
        if (srcAspect > dstAspect)
        {
            cropH = source.Height;
            cropW = (int)Math.Round(cropH * dstAspect);
            cropX = (source.Width - cropW) / 2;
            cropY = 0;
        }
        else
        {
            cropW = source.Width;
            cropH = (int)Math.Round(cropW / dstAspect);
            cropX = 0;
            cropY = (source.Height - cropH) / 2;
        }

        using var subset = new SKBitmap(cropW, cropH);
        source.ExtractSubset(subset, SKRectI.Create(cropX, cropY, cropW, cropH));

        using var resized = subset.Resize(new SKImageInfo(targetWidth, targetHeight), SKSamplingOptions.Default);
        using var img = SKImage.FromBitmap(resized);
        using var data = img.Encode(SKEncodedImageFormat.Webp, 85);
        return data.ToArray();
    }
}
