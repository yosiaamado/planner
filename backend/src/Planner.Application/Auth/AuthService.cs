using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Application.JoinPlans;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Auth;

public sealed class AuthService(
    IAppDbContext db,
    IAppClock clock,
    ICurrentUser currentUser,
    IPasswordHasher hasher,
    LoginThrottle throttle,
    AccountProvisioner provisioner,
    JoinPlanInviteService joinInvites) : IApplicationService
{
    private const int MaxUserAgentLength = 512;
    private const string UniqueViolationSqlState = "23505";
    private static string? _dummyHash;

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public async Task<LoginResult> LoginAsync(string email, string password, string ip, string? userAgent, CancellationToken ct)
    {
        var emailNormalized = NormalizeEmail(email);
        await throttle.BeginAttemptAsync(emailNormalized, ip, includeEmailBucket: true, ct);

        var user = await db.Users.FirstOrDefaultAsync(u => u.EmailNormalized == emailNormalized, ct);
        // Unknown emails still pay for one hash so response time does not reveal which emails exist.
        var verified = hasher.Verify(password, user?.PasswordHash ?? DummyHash());
        if (user is null || !verified)
        {
            throw new DomainException(ErrorCodes.InvalidCredentials, "Email atau password salah.");
        }

        var token = SessionTokens.Generate();
        var now = clock.Now;
        db.Sessions.Add(new Session
        {
            UserId = user.Id,
            TokenHash = SessionTokens.Hash(token),
            UserAgent = Truncate(userAgent),
            IpTerakhir = ip,
            CreatedAt = now,
            LastSeenAt = now,
            CookieIssuedAt = now,
        });
        await db.SaveChangesAsync(ct);
        await throttle.ClearAsync(emailNormalized, ip, CancellationToken.None);

        return new LoginResult(new UserDto(user.Id, user.Email, user.Name), token);
    }

    public async Task<LoginResult> RegisterAsync(
        string email, string password, string? name, string? honeypot, string ip, string? userAgent, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(honeypot))
        {
            throw new DomainException(ErrorCodes.ValidationFailed, "Pendaftaran tidak dapat diproses.");
        }

        var trimmed = email.Trim();
        var emailNormalized = NormalizeEmail(email);
        if (await db.Users.AnyAsync(u => u.EmailNormalized == emailNormalized, ct))
        {
            throw EmailTaken();
        }

        var now = clock.Now;
        var displayName = string.IsNullOrWhiteSpace(name) ? trimmed[..trimmed.IndexOf('@')] : name.Trim();
        var user = new User
        {
            Email = trimmed,
            EmailNormalized = emailNormalized,
            Name = displayName,
            PasswordHash = hasher.Hash(password),
            CreatedAt = now,
        };
        db.Users.Add(user);
        provisioner.Provision(user.Id);
        await joinInvites.StageInvitationsForNewUserAsync(user.Id, emailNormalized, ct);

        var token = SessionTokens.Generate();
        db.Sessions.Add(new Session
        {
            UserId = user.Id,
            TokenHash = SessionTokens.Hash(token),
            UserAgent = Truncate(userAgent),
            IpTerakhir = ip,
            CreatedAt = now,
            LastSeenAt = now,
            CookieIssuedAt = now,
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is DbException { SqlState: UniqueViolationSqlState })
        {
            throw EmailTaken();
        }

        return new LoginResult(new UserDto(user.Id, user.Email, user.Name), token);
    }

    public async Task<MeResponse> GetMeAsync(CancellationToken ct)
    {
        var user = await LoadCurrentUserAsync(ct);
        return new MeResponse(new UserDto(user.Id, user.Email, user.Name), currentUser.SessionId);
    }

    public async Task ChangePasswordAsync(string currentPassword, string newPassword, string ip, CancellationToken ct)
    {
        var user = await LoadCurrentUserAsync(ct);
        // The email bucket is skipped: anyone who knows the email could fill it and block the owner's password change.
        var attemptId = await throttle.BeginAttemptAsync(user.EmailNormalized, ip, includeEmailBucket: false, ct);

        if (!hasher.Verify(currentPassword, user.PasswordHash))
        {
            throw new DomainException(ErrorCodes.CurrentPasswordWrong, "Password saat ini salah.");
        }

        await throttle.ReleaseAsync(attemptId, ct);

        var now = clock.Now;
        user.PasswordHash = hasher.Hash(newPassword);
        user.PasswordChangedAt = now;
        var others = await db.Sessions.Where(s => s.RevokedAt == null && s.Id != currentUser.SessionId).ToListAsync(ct);
        foreach (var session in others)
        {
            session.RevokedAt = now;
        }

        await db.SaveChangesAsync(ct);
    }

    // Users has no global filter (login must find it by email), so every read here is pinned to the session user.
    private async Task<User> LoadCurrentUserAsync(CancellationToken ct) =>
        await db.Users.FirstOrDefaultAsync(u => u.Id == currentUser.UserId, ct)
        ?? throw new NotFoundException();

    private static DomainException EmailTaken() =>
        new(ErrorCodes.EmailTaken, "Email ini sudah terdaftar. Silakan masuk.");

    private string DummyHash() => _dummyHash ??= hasher.Hash("dummy-password-for-timing");

    private static string Truncate(string? userAgent) =>
        userAgent is null ? "" : userAgent.Length <= MaxUserAgentLength ? userAgent : userAgent[..MaxUserAgentLength];
}
