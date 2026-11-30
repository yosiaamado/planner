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
    }
}
