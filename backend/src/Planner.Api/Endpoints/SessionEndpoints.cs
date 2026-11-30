using Planner.Api.Http;
using Planner.Application.Auth;

namespace Planner.Api.Endpoints;

public sealed class SessionEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sessions").WithTags("Sessions");

        group.MapGet("/", async (SessionService sessions, CancellationToken ct) => Results.Ok(await sessions.ListAsync(ct)));

        group.MapDelete(
            "/{id:guid}",
            async (Guid id, HttpContext http, SessionService sessions, SessionCookie cookie, CancellationToken ct) =>
            {
                if (await sessions.RevokeAsync(id, ct))
                {
                    cookie.Clear(http.Response);
                }

                return Results.NoContent();
            });
    }
}
