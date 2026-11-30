using Planner.Api.Http;
using Planner.Application.Scenarios;

namespace Planner.Api.Endpoints;

public sealed class ScenarioEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/scenarios").WithTags("Scenarios");

        group.MapGet("/", async (ScenarioService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)));

        group.MapPost(
                "/",
                async (UpsertScenarioRequest request, ScenarioService service, CancellationToken ct) =>
                {
                    var created = await service.CreateAsync(request, ct);
                    return Results.Created($"/api/scenarios/{created.Id}", created);
                })
            .WithValidation<UpsertScenarioRequest>();

        group.MapPut(
                "/{id:guid}",
                async (Guid id, UpsertScenarioRequest request, ScenarioService service, CancellationToken ct) =>
                    Results.Ok(await service.UpdateAsync(id, request, ct)))
            .WithValidation<UpsertScenarioRequest>();

        group.MapDelete(
            "/{id:guid}",
            async (Guid id, ScenarioService service, CancellationToken ct) =>
            {
                await service.DeleteAsync(id, ct);
                return Results.NoContent();
            });
    }
}
