using Planner.Api.Http;
using Planner.Application.Platforms;

namespace Planner.Api.Endpoints;

public sealed class PlatformEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/platforms").WithTags("Platforms");

        group.MapGet(
            "/",
            async (bool? includeArchived, PlatformService service, CancellationToken ct) =>
                Results.Ok(await service.ListAsync(includeArchived ?? false, ct)));

        group.MapPost(
                "/",
                async (PlatformRequest request, PlatformService service, CancellationToken ct) =>
                {
                    var platform = await service.CreateAsync(request, ct);
                    return Results.Created($"/api/platforms/{platform.Id}", platform);
                })
            .WithValidation<PlatformRequest>();

        group.MapPut(
                "/{id:guid}",
                async (Guid id, PlatformRequest request, PlatformService service, CancellationToken ct) =>
                    Results.Ok(await service.UpdateAsync(id, request, ct)))
            .WithValidation<PlatformRequest>();

        group.MapPost("/{id:guid}/archive", async (Guid id, PlatformService service, CancellationToken ct) =>
            Results.Ok(await service.SetArchivedAsync(id, true, ct)));
        group.MapPost("/{id:guid}/unarchive", async (Guid id, PlatformService service, CancellationToken ct) =>
            Results.Ok(await service.SetArchivedAsync(id, false, ct)));

        group.MapDelete(
            "/{id:guid}",
            async (Guid id, PlatformService service, CancellationToken ct) =>
            {
                await service.DeleteAsync(id, ct);
                return Results.NoContent();
            });
    }
}
