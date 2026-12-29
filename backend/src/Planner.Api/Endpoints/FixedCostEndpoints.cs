using Planner.Api.Http;
using Planner.Application.FixedCosts;

namespace Planner.Api.Endpoints;

public sealed class FixedCostEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/fixed-costs").WithTags("FixedCosts");

        group.MapGet("/", async (FixedCostService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)));

        group.MapPost(
                "/",
                async (CreateFixedCostRequest request, FixedCostService service, CancellationToken ct) =>
                {
                    var created = await service.CreateAsync(request, ct);
                    return Results.Created($"/api/fixed-costs/{created.PlatformId}", created);
                })
            .WithValidation<CreateFixedCostRequest>();

        group.MapPut(
                "/{id:guid}",
                async (Guid id, UpdateFixedCostRequest request, FixedCostService service, CancellationToken ct) =>
                    Results.Ok(await service.UpdateAsync(id, request, ct)))
            .WithValidation<UpdateFixedCostRequest>();
    }
}
