using Planner.Api.Http;
using Planner.Application.JoinPlans;

namespace Planner.Api.Endpoints;

public sealed class GabungEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/gabung").WithTags("Gabung").AddEndpointFilter<JoinCodeRateLimitFilter>();

        group.MapGet(
            "/{kode}",
            async (string kode, JoinPlanInviteService service, CancellationToken ct) => Results.Ok(await service.PreviewAsync(kode, ct)));

        group.MapPost(
            "/{kode}",
            async (string kode, JoinByCodeRequest? request, JoinPlanInviteService service, CancellationToken ct) =>
            {
                var (result, created) = await service.JoinAsync(kode, request, ct);
                return created ? Results.Created($"/api/join-plans/{result.JoinPlanId}", result) : Results.Ok(result);
            });
    }
}
