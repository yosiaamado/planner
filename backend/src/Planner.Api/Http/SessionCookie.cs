using Microsoft.Extensions.Options;
using Planner.Application.Auth;

namespace Planner.Api.Http;

// Max-Age equals the server idle timeout. The cookie is only reissued (sliding) once its last issue is older than
// Auth:RefreshAfterHours, so the browser may drop it up to that long before the server would, giving an effective
// idle window of IdleTimeoutDays minus at most RefreshAfterHours.
public sealed class SessionCookie(IConfiguration configuration, IOptions<SessionPolicyOptions> policy)
{
    public string Name { get; } = configuration["Auth:CookieName"] is { Length: > 0 } name ? name : "dp_session";

    private bool Secure { get; } = configuration.GetValue("Auth:CookieSecure", true);

    public TimeSpan MaxAge => policy.Value.IdleTimeout;

    public void Append(HttpResponse response, string token) =>
        response.Cookies.Append(Name, token, Options(MaxAge));

    public void Clear(HttpResponse response) =>
        response.Cookies.Append(Name, "", Options(TimeSpan.Zero));

    private CookieOptions Options(TimeSpan maxAge) => new()
    {
        HttpOnly = true,
        Secure = Secure,
        SameSite = SameSiteMode.Lax,
        Path = "/",
        MaxAge = maxAge,
    };
}
