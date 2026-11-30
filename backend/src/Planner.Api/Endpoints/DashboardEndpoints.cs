using Planner.Application.Dashboard;

namespace Planner.Api.Endpoints;

public sealed class DashboardEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app) =>
        app.MapGet(
                "/api/dashboard",
                async (DashboardService service, CancellationToken ct) => Results.Ok(await service.GetAsync(ct)))
            .WithTags("Dashboard");
}
