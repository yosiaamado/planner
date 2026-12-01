namespace Planner.Application.Auth;

public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string phc);
}

public sealed record LoginRequest(string? Email, string? Password);

public sealed record RegisterRequest(string? Email, string? Password, string? Name, string? Website);

public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);

public sealed record UserDto(Guid Id, string Email, string Name);

public sealed record LoginResponse(UserDto User);

public sealed record MeResponse(UserDto User, Guid SessionId);

public sealed record LoginResult(UserDto User, string Token);

public sealed record SessionDto(
    Guid Id, string DeviceLabel, string UserAgent, string IpLast, DateTimeOffset CreatedAt, DateTimeOffset LastSeenAt, bool Current);

public sealed record AuthenticatedSession(Guid UserId, Guid SessionId, bool ReissueCookie);
