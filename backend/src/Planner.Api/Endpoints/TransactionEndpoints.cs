using Planner.Api.Http;
using Planner.Application.Transactions;
using Planner.Domain.Common;

namespace Planner.Api.Endpoints;

public sealed class TransactionEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/transactions").WithTags("Transactions");

        group.MapGet(
            "/",
            async (YearMonth? bulan, Guid? platformId, string? jenis, string? q, int? page, int? pageSize, TransactionService service, CancellationToken ct) =>
                Results.Ok(await service.ListAsync(new TransactionFilter(bulan, platformId, jenis, q, page, pageSize), ct)));

        group.MapPost(
                "/",
                async (CreateTransactionRequest request, TransactionService service, CancellationToken ct) =>
                {
                    var result = await service.CreateAsync(request, ct);
                    return Results.Created($"/api/transactions/{result.Transaction.Id}", result);
                })
            .WithValidation<CreateTransactionRequest>();

        group.MapPut(
                "/{id:guid}",
                async (Guid id, UpdateTransactionRequest request, TransactionService service, CancellationToken ct) =>
                    Results.Ok(await service.UpdateAsync(id, request, ct)))
            .WithValidation<UpdateTransactionRequest>();

        group.MapDelete(
            "/{id:guid}",
            async (Guid id, TransactionService service, CancellationToken ct) =>
            {
                await service.DeleteAsync(id, ct);
                return Results.NoContent();
            });
    }
}
