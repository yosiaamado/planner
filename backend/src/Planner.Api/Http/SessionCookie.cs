namespace Planner.Api.Http;

public sealed class SessionCookie(IConfiguration configuration)
{
    public const int MaxAgeSeconds = 400 * 24 * 60 * 60;

    public string Name { get; } = configuration["Auth:CookieName"] is { Length: > 0 } name ? name : "dp_session";

    private bool Secure { get; } = configuration.GetValue("Auth:CookieSecure", true);

    public void Append(HttpResponse response, string token) =>
        response.Cookies.Append(Name, token, Options(TimeSpan.FromSeconds(MaxAgeSeconds)));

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
