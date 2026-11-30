using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Auth;

public sealed class LoginThrottle(IAppDbContext db, IAppClock clock) : IApplicationService
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Retention = TimeSpan.FromDays(1);

    // The attempt row is written before the password is hashed and counts as a failure until released, so parallel
    // requests cannot all pass the check before any of them records. Each insert commits before its own count runs.
    public async Task<long> BeginAttemptAsync(string emailNormalized, string ip, bool includeEmailBucket, CancellationToken ct)
    {
        var now = clock.Now;
        var attempt = new LoginFailure { EmailNormalized = emailNormalized, Ip = ip, CreatedAt = now };
        db.LoginFailures.Add(attempt);
        await db.SaveChangesAsync(ct);

        var cutoff = (now - Window).ToUniversalTime();
        var byIp = db.LoginFailures.Where(f => f.CreatedAt > cutoff && f.Ip == ip);
        var buckets = includeEmailBucket
            ? new[] { db.LoginFailures.Where(f => f.CreatedAt > cutoff && f.EmailNormalized == emailNormalized), byIp }
            : new[] { byIp };

        var retryAt = DateTimeOffset.MinValue;
        foreach (var query in buckets)
        {
            var count = await query.CountAsync(ct);
            if (count <= MaxFailures)
            {
                continue;
            }

            // Counts include this attempt; the block lifts once enough older rows age out to leave MaxFailures - 1.
            var releasing = await query.OrderBy(f => f.CreatedAt).ThenBy(f => f.Id)
                .Skip(count - 1 - MaxFailures).Select(f => f.CreatedAt).FirstAsync(ct);
            var lifts = releasing + Window;
            retryAt = lifts > retryAt ? lifts : retryAt;
        }

        if (retryAt == DateTimeOffset.MinValue)
        {
            return attempt.Id;
        }

        // A rejected attempt must not extend the lock, so its row goes away.
        await ReleaseAsync(attempt.Id, ct);
        var seconds = Math.Max(1, (int)Math.Ceiling((retryAt - now).TotalSeconds));
        var minutes = (seconds + 59) / 60;
        throw new DomainException(
            ErrorCodes.LoginLocked,
            $"Terlalu banyak percobaan login. Coba lagi dalam {minutes} menit.",
            new Dictionary<string, object?> { ["retryAfterSeconds"] = seconds });
    }

    public async Task ReleaseAsync(long attemptId, CancellationToken ct) =>
        await db.LoginFailures.Where(f => f.Id == attemptId).ExecuteDeleteAsync(ct);

    public async Task ClearAsync(string emailNormalized, string ip, CancellationToken ct)
    {
        var stale = (clock.Now - Retention).ToUniversalTime();
        await db.LoginFailures
            // Only this email's rows (plus stale ones). Clearing by IP would let any account holder
            // reset the owner's email bucket from their own IP after guessing.
            .Where(f => f.EmailNormalized == emailNormalized || f.CreatedAt < stale)
            .ExecuteDeleteAsync(ct);
    }
}
