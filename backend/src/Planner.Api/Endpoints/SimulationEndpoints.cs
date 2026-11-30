using Planner.Api.Http;
using Planner.Application.Simulation;

namespace Planner.Api.Endpoints;

public sealed class SimulationEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/simulations").WithTags("Simulation");

        group.MapPost(
                "/run",
                async (RunSimulationRequest request, SimulationService service, CancellationToken ct) =>
                    Results.Ok(await service.RunAsync(request, ct)))
            .WithValidation<RunSimulationRequest>();

        group.MapPost(
                "/minimal-principal",
                async (MinimalPrincipalRequest request, SimulationService service, CancellationToken ct) =>
                    Results.Ok(await service.MinimalPrincipalAsync(request, ct)))
            .WithValidation<MinimalPrincipalRequest>();

        group.MapPost(
                "/apply",
                async (ApplySimulationRequest request, SimulationApplyService service, CancellationToken ct) =>
                    Results.Created("/api/loans", await service.ApplyAsync(request, ct)))
            .WithValidation<ApplySimulationRequest>();

        group.MapPost("/break-even", (BreakEvenRequest request) => Results.Ok(SimulationService.BreakEven(request)))
            .WithValidation<BreakEvenRequest>();
    }
}
