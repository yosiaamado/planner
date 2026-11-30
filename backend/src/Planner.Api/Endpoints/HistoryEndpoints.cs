using Planner.Application.History;

namespace Planner.Api.Endpoints;

public sealed class HistoryEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app) =>
        app.MapGet("/api/history", async (HistoryService service, CancellationToken ct) => Results.Ok(await service.GetAsync(ct)))
            .WithTags("History");
}
