using Planner.Api.Http;
using Planner.Application.JoinPlans;

namespace Planner.Api.Endpoints;

public sealed class JoinPlanEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/join-plans").WithTags("JoinPlans");

        group.MapGet("/", async (JoinPlanService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)));

        group.MapPost(
                "/",
                async (CreateJoinPlanRequest request, JoinPlanService service, CancellationToken ct) =>
                {
                    var result = await service.CreateAsync(request, ct);
                    return Results.Created($"/api/join-plans/{result.Id}", result);
                })
            .WithValidation<CreateJoinPlanRequest>();

        group.MapGet(
            "/{id:guid}",
            async (Guid id, JoinPlanService service, CancellationToken ct) => Results.Ok(await service.GetAsync(id, ct)));

        group.MapPut(
                "/{id:guid}",
                async (Guid id, UpdateJoinPlanRequest request, JoinPlanService service, CancellationToken ct) =>
                    Results.Ok(await service.UpdateAsync(id, request, ct)))
            .WithValidation<UpdateJoinPlanRequest>();

        group.MapDelete(
            "/{id:guid}",
            async (Guid id, JoinPlanService service, CancellationToken ct) =>
            {
                await service.DeleteAsync(id, ct);
                return Results.NoContent();
            });

        group.MapPost(
                "/{id:guid}/entries",
                async (Guid id, CreateJoinPlanEntryRequest request, JoinPlanService service, CancellationToken ct) =>
                {
                    var (entry, created) = await service.CreateEntryAsync(id, request, ct);
                    return created ? Results.Created($"/api/join-plans/{id}", entry) : Results.Ok(entry);
                })
            .WithValidation<CreateJoinPlanEntryRequest>();

        group.MapDelete(
            "/{id:guid}/entries/{entryId:guid}",
            async (Guid id, Guid entryId, JoinPlanService service, CancellationToken ct) =>
            {
                await service.DeleteEntryAsync(id, entryId, ct);
                return Results.NoContent();
            });

        group.MapGet(
            "/{id:guid}/invite",
            async (Guid id, JoinPlanInviteService service, CancellationToken ct) => Results.Ok(await service.GetAsync(id, ct)));

        group.MapPost(
            "/{id:guid}/invite",
            async (Guid id, JoinPlanInviteService service, CancellationToken ct) =>
                Results.Created($"/api/join-plans/{id}/invite", await service.CreateAsync(id, ct)));

        group.MapDelete(
            "/{id:guid}/invite",
            async (Guid id, JoinPlanInviteService service, CancellationToken ct) =>
            {
                await service.RevokeAsync(id, ct);
                return Results.NoContent();
            });

        group.MapGet(
            "/{id:guid}/emails",
            async (Guid id, JoinPlanInviteService service, CancellationToken ct) => Results.Ok(await service.ListEmailsAsync(id, ct)));

        group.MapPost(
                "/{id:guid}/emails",
                async (Guid id, AddJoinPlanEmailRequest request, JoinPlanInviteService service, CancellationToken ct) =>
                {
                    var (item, created) = await service.AddEmailAsync(id, request, ct);
                    return created ? Results.Created($"/api/join-plans/{id}/emails", item) : Results.Ok(item);
                })
            .AddEndpointFilter<JoinEmailRateLimitFilter>()
            .WithValidation<AddJoinPlanEmailRequest>();

        group.MapDelete(
            "/{id:guid}/emails/{emailId:guid}",
            async (Guid id, Guid emailId, JoinPlanInviteService service, CancellationToken ct) =>
            {
                await service.RemoveEmailAsync(id, emailId, ct);
                return Results.NoContent();
            });

        group.MapPost(
            "/{id:guid}/keluar",
            async (Guid id, JoinPlanService service, CancellationToken ct) => Results.Ok(await service.LeaveAsync(id, ct)));

        group.MapDelete(
            "/{id:guid}/members/{memberId:guid}",
            async (Guid id, Guid memberId, JoinPlanService service, CancellationToken ct) =>
                Results.Ok(await service.RemoveMemberAsync(id, memberId, ct)));
    }
}
