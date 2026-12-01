using Planner.Api.Http;
using Planner.Application.Auth;

namespace Planner.Api.Endpoints;

public sealed class AuthEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost(
                "/login",
                async (LoginRequest request, HttpContext http, AuthService auth, ClientIpResolver ips, SessionCookie cookie, CancellationToken ct) =>
                {
                    var result = await auth.LoginAsync(
                        request.Email!, request.Password!, ips.Resolve(http), http.Request.Headers.UserAgent.ToString(), ct);
                    cookie.Append(http.Response, result.Token);
                    return Results.Ok(new LoginResponse(result.User));
                })
            .AllowAnonymous()
            .WithValidation<LoginRequest>();

        group.MapPost(
                "/register",
                async (RegisterRequest request, HttpContext http, AuthService auth, ClientIpResolver ips, SessionCookie cookie, CancellationToken ct) =>
                {
                    var result = await auth.RegisterAsync(
                        request.Email!, request.Password!, request.Name, request.Website, ips.Resolve(http),
                        http.Request.Headers.UserAgent.ToString(), ct);
                    cookie.Append(http.Response, result.Token);
                    return Results.Json(new LoginResponse(result.User), statusCode: StatusCodes.Status201Created);
                })
            .AllowAnonymous()
            .WithValidation<RegisterRequest>();

        group.MapGet("/me", async (AuthService auth, CancellationToken ct) => Results.Ok(await auth.GetMeAsync(ct)));

        group.MapPost(
            "/logout",
            async (HttpContext http, SessionService sessions, SessionCookie cookie, CancellationToken ct) =>
            {
                await sessions.RevokeCurrentAsync(ct);
                cookie.Clear(http.Response);
                return Results.NoContent();
            });

        group.MapPost(
            "/logout-all",
            async (HttpContext http, SessionService sessions, SessionCookie cookie, CancellationToken ct) =>
            {
                await sessions.RevokeAllAsync(ct);
                cookie.Clear(http.Response);
                return Results.NoContent();
            });

        group.MapPost(
                "/change-password",
                async (ChangePasswordRequest request, HttpContext http, AuthService auth, ClientIpResolver ips, CancellationToken ct) =>
                {
                    await auth.ChangePasswordAsync(request.CurrentPassword!, request.NewPassword!, ips.Resolve(http), ct);
                    return Results.NoContent();
                })
            .WithValidation<ChangePasswordRequest>();
    }
}
