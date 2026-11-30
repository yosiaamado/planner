using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Planner.Application.Auth;
using Planner.Domain.Common;

namespace Planner.Api.Http;

public sealed class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    SessionCookie cookie,
    ClientIpResolver clientIps)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Session";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Cookies.TryGetValue(cookie.Name, out var token) || string.IsNullOrEmpty(token))
        {
            return AuthenticateResult.NoResult();
        }

        var sessions = Context.RequestServices.GetRequiredService<SessionService>();
        var session = await sessions.AuthenticateAsync(token, clientIps.Resolve(Context), Request.Headers.UserAgent.ToString(), Context.RequestAborted);
        if (session is null)
        {
            return AuthenticateResult.Fail("Sesi tidak dikenal atau sudah dicabut.");
        }

        if (session.ReissueCookie)
        {
            cookie.Append(Response, token);
        }

        var identity = new ClaimsIdentity(
            [new Claim(CurrentUser.UserIdClaim, session.UserId.ToString()), new Claim(CurrentUser.SessionIdClaim, session.SessionId.ToString())],
            SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        if (Request.Cookies.ContainsKey(cookie.Name))
        {
            cookie.Clear(Response);
        }

        await ProblemWriter.WriteAsync(Context, ErrorCodes.Unauthenticated, "Sesi tidak valid. Silakan masuk kembali.");
    }
}
