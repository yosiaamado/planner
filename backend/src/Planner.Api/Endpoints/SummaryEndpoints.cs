using Planner.Application.Summary;

namespace Planner.Api.Endpoints;

public sealed class SummaryEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/summary").WithTags("Summary");

        group.MapGet(
            "/",
            async (string? mode, string? from, string? to, SummaryService service, CancellationToken ct) =>
                Results.Ok(await service.GetAsync(mode, from, to, ct)));

        group.MapGet(
            "/platforms",
            async (string? mode, string? from, string? to, SummaryService service, CancellationToken ct) =>
                Results.Ok(await service.GetPlatformsAsync(mode, from, to, ct)));
    }
}
