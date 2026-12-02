using Planner.Api.Http;
using Planner.Application.Common;
using Planner.Application.Savings;
using Planner.Domain.Common;

namespace Planner.Api.Endpoints;

public sealed class SavingsEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/savings").WithTags("Savings");

        group.MapGet("/", async (SavingsService service, CancellationToken ct) => Results.Ok(await service.GetAsync(ct)));

        group.MapPost(
                "/entries",
                async (CreateSavingsEntryRequest request, SavingsService service, CancellationToken ct) =>
                {
                    var result = await service.CreateEntryAsync(request, ct);
                    return Results.Created($"/api/savings/entries/{result.Id}", result);
                })
            .WithValidation<CreateSavingsEntryRequest>();

        group.MapDelete(
            "/entries/{id:guid}",
            async (Guid id, SavingsService service, CancellationToken ct) =>
            {
                await service.DeleteEntryAsync(id, ct);
                return Results.NoContent();
            });

        group.MapPut(
                "/plan",
                async (PutSavingsPlanRequest request, SavingsService service, CancellationToken ct) =>
                    Results.Ok(await service.PutPlanAsync(request, ct)))
            .WithValidation<PutSavingsPlanRequest>();

        group.MapPost(
                "/plan/fill",
                async (FillSavingsPlanRequest request, SavingsService service, CancellationToken ct) =>
                    Results.Ok(await service.FillPlanAsync(request, ct)))
            .WithValidation<FillSavingsPlanRequest>();

        group.MapPost(
                "/plan-checks",
                async (SavingsPlanCheckRequest request, SavingsService service, CancellationToken ct) =>
                {
                    var result = await service.CheckPlanAsync(request, ct);
                    return Results.Created($"/api/savings/plan-checks?bulan={request.Bulan}", result);
                })
            .WithValidation<SavingsPlanCheckRequest>();

        group.MapDelete(
            "/plan-checks",
            async (string? bulan, SavingsService service, CancellationToken ct) =>
            {
                if (!YearMonth.TryParse(bulan, out var month))
                {
                    throw QueryParsing.Invalid("bulan", string.IsNullOrWhiteSpace(bulan) ? "Bulan wajib diisi." : "Format bulan harus yyyy-MM.");
                }

                await service.UncheckPlanAsync(month, ct);
                return Results.NoContent();
            });
    }
}
