using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Domain.Common;

namespace Planner.Application.Auth;

public sealed class SessionService(IAppDbContext db, IAppClock clock, ICurrentUser currentUser, IOptions<SessionPolicyOptions> options)
    : IApplicationService
{
    private static readonly TimeSpan LastSeenGranularity = TimeSpan.FromMinutes(5);

    // The only query that bypasses the user filter: the session is looked up by its secret hash before the user is known.
    public async Task<AuthenticatedSession?> AuthenticateAsync(string token, string ip, string? userAgent, CancellationToken ct)
    {
        if (!SessionTokens.IsWellFormed(token))
        {
            return null;
        }

        var hash = SessionTokens.Hash(token);
        var session = await db.Sessions.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.TokenHash == hash && s.RevokedAt == null, ct);
        if (session is null)
        {
            return null;
        }

        var now = clock.Now;
        if (now - session.LastSeenAt > options.Value.IdleTimeout)
        {
            // Idle too long: the session ends for good, exactly as if the user had revoked it.
            session.RevokedAt = now;
            await db.SaveChangesAsync(ct);
            return null;
        }

        var reissue = now - session.CookieIssuedAt > TimeSpan.FromHours(options.Value.RefreshAfterHours);
        var touch = now - session.LastSeenAt > LastSeenGranularity;
        if (reissue)
        {
            session.CookieIssuedAt = now;
        }

        if (touch)
        {
            session.LastSeenAt = now;
            session.IpTerakhir = ip;
        }

        if (reissue || touch)
        {
            await db.SaveChangesAsync(ct);
        }

        return new AuthenticatedSession(session.UserId, session.Id, reissue);
    }

    public async Task<IReadOnlyList<SessionDto>> ListAsync(CancellationToken ct)
    {
        var idleSince = (clock.Now - options.Value.IdleTimeout).ToUniversalTime();
        var rows = await db.Sessions.Where(s => s.RevokedAt == null && s.LastSeenAt >= idleSince).OrderByDescending(s => s.LastSeenAt).ToListAsync(ct);
        return rows
            .Select(s => new SessionDto(
                s.Id, DeviceLabel.From(s.UserAgent), s.UserAgent, s.IpTerakhir,
                JakartaTime.ToLocal(s.CreatedAt), JakartaTime.ToLocal(s.LastSeenAt), s.Id == currentUser.SessionId))
            .ToList();
    }

    // Returns true when the revoked session is the caller's own, so the endpoint can clear the cookie.
    public async Task<bool> RevokeAsync(Guid id, CancellationToken ct)
    {
        var affected = await db.Sessions.Where(s => s.Id == id && s.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.RevokedAt, clock.Now.ToUniversalTime()), ct);
        return affected == 0 ? throw new NotFoundException() : id == currentUser.SessionId;
    }

    public async Task RevokeCurrentAsync(CancellationToken ct) =>
        await db.Sessions.Where(s => s.Id == currentUser.SessionId && s.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.RevokedAt, clock.Now.ToUniversalTime()), ct);

    public async Task RevokeAllAsync(CancellationToken ct) =>
        await db.Sessions.Where(s => s.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.RevokedAt, clock.Now.ToUniversalTime()), ct);
}

public sealed class SessionPolicyOptions
{
    public const string Section = "Auth";

    public int RefreshAfterHours { get; set; } = 24;

    // A session unused for this many days is rejected and revoked; the cookie Max-Age uses the same value.
    public int IdleTimeoutDays { get; set; } = 30;

    public TimeSpan IdleTimeout => TimeSpan.FromDays(Math.Clamp(IdleTimeoutDays, 1, 365));
}
