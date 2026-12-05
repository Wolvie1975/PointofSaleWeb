using System.Security.Cryptography;
using System.Text;
using HealingHideaway.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace HealingHideaway.Core;

public sealed record StaffSessionInfo(Guid StaffUserId, string Email, string DisplayName);

public sealed record SignInResult(bool Succeeded, string? SessionKey, StaffSessionInfo? User, string? ErrorMessage);

public sealed class StaffAuthService(
    IDbContextFactory<HhDbContext> dbFactory,
    IMemoryCache cache,
    TimeProvider timeProvider)
{
    private const int MaxFailures = 5;
    private static readonly TimeSpan LockoutWindow = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(30);
    private static readonly PasswordHasher<object> Hasher = new();

    public async Task<SignInResult> SignInAsync(
        string email,
        string password,
        string clientIp,
        CancellationToken ct = default)
    {
        string normalizedEmail = email.Trim().ToLowerInvariant();
        string rlKey = $"staff_rl:{clientIp}:{normalizedEmail}";

        int failures = cache.GetOrCreate(rlKey, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = LockoutWindow;
            return 0;
        });

        if (failures >= MaxFailures)
        {
            return new SignInResult(false, null, null, "Too many attempts. Try again in a few minutes.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var user = await db.StaffUsers
            .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail && u.DisabledAt == null, ct);

        if (user is null)
        {
            RecordFailure(rlKey, failures);
            return new SignInResult(false, null, null, "That email and password don't match.");
        }

        var verify = Hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (verify == PasswordVerificationResult.Failed)
        {
            RecordFailure(rlKey, failures);
            return new SignInResult(false, null, null, "That email and password don't match.");
        }

        if (verify == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = Hasher.HashPassword(user, password);
        }

        cache.Remove(rlKey);

        return await CreateSessionAsync(db, user, ct);
    }

    public async Task<SignInResult> SignInDevAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var user = await db.StaffUsers
            .FirstOrDefaultAsync(u => u.DisabledAt == null, ct);

        if (user is null)
        {
            user = new StaffUser
            {
                Email = "lindsey@dev.local",
                DisplayName = "Lindsey",
                PasswordHash = HashPassword(Base64UrlEncode(RandomNumberGenerator.GetBytes(32))),
            };
            db.StaffUsers.Add(user);
            await db.SaveChangesAsync(ct);
        }

        return await CreateSessionAsync(db, user, ct);
    }

    private async Task<SignInResult> CreateSessionAsync(HhDbContext db, StaffUser user, CancellationToken ct)
    {
        string sessionKey = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        byte[] sessionHash = HashKey(sessionKey);
        var now = CentralClock.Now(timeProvider);

        db.StaffSessions.Add(new StaffSession
        {
            SessionHash = sessionHash,
            StaffUserId = user.StaffUserId,
            Channel = "Web",
            CsrfToken = Base64UrlEncode(RandomNumberGenerator.GetBytes(32)),
            CreatedAt = now,
            LastSeenAt = now,
            ExpiresAt = now.Add(IdleTimeout),
        });

        await db.SaveChangesAsync(ct);

        return new SignInResult(
            true,
            sessionKey,
            new StaffSessionInfo(user.StaffUserId, user.Email, user.DisplayName),
            null);
    }

    public async Task<StaffSessionInfo?> ValidateAndSlideAsync(string sessionKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(sessionKey))
        {
            return null;
        }

        byte[] hash = HashKey(sessionKey);
        var now = CentralClock.Now(timeProvider);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var session = await db.StaffSessions
            .Include(s => s.StaffUser)
            .FirstOrDefaultAsync(s => s.SessionHash == hash && s.Channel == "Web" && s.ExpiresAt > now, ct);

        if (session is null || session.StaffUser.DisabledAt != null)
        {
            return null;
        }

        session.LastSeenAt = now;
        session.ExpiresAt = now.Add(IdleTimeout);
        await db.SaveChangesAsync(ct);

        return new StaffSessionInfo(session.StaffUserId, session.StaffUser.Email, session.StaffUser.DisplayName);
    }

    public async Task RevokeAsync(string sessionKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(sessionKey))
        {
            return;
        }

        byte[] hash = HashKey(sessionKey);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.StaffSessions
            .Where(s => s.SessionHash == hash)
            .ExecuteDeleteAsync(ct);
    }

    public static string HashPassword(string password) => Hasher.HashPassword(new object(), password);

    private void RecordFailure(string rlKey, int currentFailures) =>
        cache.Set(rlKey, currentFailures + 1, LockoutWindow);

    private static byte[] HashKey(string key) => SHA256.HashData(Encoding.UTF8.GetBytes(key));

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
