using Planner.Application.LivingCost;
using Planner.Domain.Common;

namespace Planner.Api.Endpoints;

public sealed class LivingCostEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/api/living-cost",
            async (YearMonth? from, YearMonth? to, LivingCostService service, CancellationToken ct) =>
                Results.Ok(await service.GetAsync(from, to, ct))).WithTags("LivingCost");
}
