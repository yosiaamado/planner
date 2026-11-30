using Planner.Application.Abstractions;

namespace Planner.Api.Http;

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public const string UserIdClaim = "sub";
    public const string SessionIdClaim = "sid";

    public bool IsAuthenticated => accessor.HttpContext?.User.Identity?.IsAuthenticated == true;

    public Guid UserId => Guid.Parse(Claim(UserIdClaim));

    public Guid SessionId => Guid.Parse(Claim(SessionIdClaim));

    private string Claim(string type) =>
        accessor.HttpContext?.User.FindFirst(type)?.Value
        ?? throw new UnauthorizedAccessException($"Missing claim {type}.");
}
