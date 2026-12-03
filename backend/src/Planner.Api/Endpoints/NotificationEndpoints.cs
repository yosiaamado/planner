using Planner.Application.Notifications;

namespace Planner.Api.Endpoints;

public sealed class NotificationEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/notifications").WithTags("Notifications");

        group.MapGet("/", async (int? limit, NotificationService service, CancellationToken ct) => Results.Ok(await service.ListAsync(limit, ct)));

        group.MapGet("/unread-count", async (NotificationService service, CancellationToken ct) => Results.Ok(await service.UnreadCountAsync(ct)));

        group.MapPost(
            "/{id:guid}/read",
            async (Guid id, NotificationService service, CancellationToken ct) =>
            {
                await service.MarkReadAsync(id, ct);
                return Results.NoContent();
            });

        group.MapPost(
            "/read-all",
            async (NotificationService service, CancellationToken ct) =>
            {
                await service.ReadAllAsync(ct);
                return Results.NoContent();
            });
    }
}
