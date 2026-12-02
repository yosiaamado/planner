using Planner.Api.Http;
using Planner.Application.Plans;
using Planner.Domain.Common;

namespace Planner.Api.Endpoints;

public sealed class PlanEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/plans").WithTags("Plans");

        group.MapGet(
            "/grid",
            async (YearMonth? from, YearMonth? to, PlanService service, CancellationToken ct) =>
                Results.Ok(await service.GridAsync(from, to, ct)));

        group.MapPut(
                "/cell",
                async (PutPlanCellRequest request, PlanService service, CancellationToken ct) =>
                    Results.Ok(await service.PutCellAsync(request, ct)))
            .WithValidation<PutPlanCellRequest>();

        group.MapPost(
                "/fill",
                async (FillPlanRequest request, PlanService service, CancellationToken ct) =>
                    Results.Ok(await service.FillAsync(request, ct)))
            .WithValidation<FillPlanRequest>();

        group.MapPost(
                "/copy-month",
                async (CopyMonthRequest request, PlanService service, CancellationToken ct) =>
                    Results.Ok(await service.CopyMonthAsync(request, ct)))
            .WithValidation<CopyMonthRequest>();

        group.MapPost(
                "/checks",
                async (CreatePlanCheckRequest request, PlanCheckService service, CancellationToken ct) =>
                {
                    var result = await service.CheckAsync(request, ct);
                    return Results.Created($"/api/plans/checks?platformId={request.PlatformId}&bulan={request.Bulan}", result);
                })
            .WithValidation<CreatePlanCheckRequest>();

        group.MapDelete(
            "/checks",
            async (string? platformId, string? bulan, PlanCheckService service, CancellationToken ct) =>
            {
                await service.UncheckAsync(platformId, bulan, ct);
                return Results.NoContent();
            });
    }
}
