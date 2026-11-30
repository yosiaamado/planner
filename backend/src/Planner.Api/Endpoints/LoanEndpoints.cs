using Planner.Api.Http;
using Planner.Application.Loans;

namespace Planner.Api.Endpoints;

public sealed class LoanEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/loans").WithTags("Loans");

        group.MapGet("/", async (LoanService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)));

        group.MapGet("/{id:guid}", async (Guid id, LoanService service, CancellationToken ct) =>
            Results.Ok(await service.GetAsync(id, ct)));

        group.MapPost(
                "/",
                async (CreateLoanRequest request, LoanService service, CancellationToken ct) =>
                {
                    var loan = await service.CreateAsync(request, ct);
                    return Results.Created($"/api/loans/{loan.Id}", loan);
                })
            .WithValidation<CreateLoanRequest>();

        group.MapPut(
                "/{id:guid}",
                async (Guid id, UpdateLoanRequest request, LoanService service, CancellationToken ct) =>
                    Results.Ok(await service.UpdateAsync(id, request, ct)))
            .WithValidation<UpdateLoanRequest>();

        group.MapPost(
                "/{id:guid}/status",
                async (Guid id, ChangeLoanStatusRequest request, LoanService service, CancellationToken ct) =>
                    Results.Ok(await service.ChangeStatusAsync(id, request.Status!.Value, ct)))
            .WithValidation<ChangeLoanStatusRequest>();

        group.MapDelete(
            "/{id:guid}",
            async (Guid id, LoanService service, CancellationToken ct) =>
            {
                await service.DeleteAsync(id, ct);
                return Results.NoContent();
            });
    }
}
