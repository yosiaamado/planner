using Planner.Api.Http;
using Planner.Application.Daily;
using Planner.Domain.Common;

namespace Planner.Api.Endpoints;

public sealed class DailyEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/daily").WithTags("Daily");

        group.MapGet("/links", async (DailyLinkService service, CancellationToken ct) => Results.Ok(await service.GetAsync(ct)));
        group.MapPut(
                "/links",
                async (PutDailyLinksRequest request, DailyLinkService service, CancellationToken ct) =>
                    Results.Ok(await service.PutAsync(request, ct)))
            .WithValidation<PutDailyLinksRequest>();

        MapCategories(group);
        MapBudgets(group);
        MapEntries(group);

        group.MapGet(
            "/overview",
            async (YearMonth? bulan, DailyOverviewService service, CancellationToken ct) => Results.Ok(await service.GetAsync(bulan, ct)));
    }

    private static void MapCategories(RouteGroupBuilder group)
    {
        var categories = group.MapGroup("/categories");

        categories.MapGet(
            "/",
            async (string? kind, bool? includeArchived, DailyCategoryService service, CancellationToken ct) =>
                Results.Ok(await service.ListAsync(kind, includeArchived ?? false, ct)));

        categories.MapPost(
                "/",
                async (CreateDailyCategoryRequest request, DailyCategoryService service, CancellationToken ct) =>
                {
                    var created = await service.CreateAsync(request, ct);
                    return Results.Created($"/api/daily/categories/{created.Id}", created);
                })
            .WithValidation<CreateDailyCategoryRequest>();

        categories.MapPut(
                "/order",
                async (ReorderDailyCategoriesRequest request, DailyCategoryService service, CancellationToken ct) =>
                {
                    await service.ReorderAsync(request, ct);
                    return Results.NoContent();
                })
            .WithValidation<ReorderDailyCategoriesRequest>();

        categories.MapPut(
                "/{id:guid}",
                async (Guid id, UpdateDailyCategoryRequest request, DailyCategoryService service, CancellationToken ct) =>
                    Results.Ok(await service.UpdateAsync(id, request, ct)))
            .WithValidation<UpdateDailyCategoryRequest>();

        categories.MapPost(
            "/{id:guid}/archive",
            async (Guid id, DailyCategoryService service, CancellationToken ct) => Results.Ok(await service.ArchiveAsync(id, ct)));

        categories.MapPost(
            "/{id:guid}/unarchive",
            async (Guid id, DailyCategoryService service, CancellationToken ct) => Results.Ok(await service.UnarchiveAsync(id, ct)));
    }

    private static void MapBudgets(RouteGroupBuilder group)
    {
        var budgets = group.MapGroup("/budgets");

        budgets.MapGet("/", async (YearMonth? bulan, DailyBudgetService service, CancellationToken ct) => Results.Ok(await service.GetAsync(bulan, ct)));

        budgets.MapPut(
                "/",
                async (PutDailyBudgetsRequest request, DailyBudgetService service, CancellationToken ct) =>
                    Results.Ok(await service.PutAsync(request, ct)))
            .WithValidation<PutDailyBudgetsRequest>();

        budgets.MapPost(
                "/copy",
                async (CopyDailyBudgetsRequest request, DailyBudgetService service, CancellationToken ct) =>
                    Results.Ok(await service.CopyAsync(request, ct)))
            .WithValidation<CopyDailyBudgetsRequest>();
    }

    private static void MapEntries(RouteGroupBuilder group)
    {
        var entries = group.MapGroup("/entries");

        entries.MapGet(
            "/",
            async (YearMonth? bulan, string? kind, Guid? categoryId, DailyEntryService service, CancellationToken ct) =>
                Results.Ok(await service.ListAsync(bulan, kind, categoryId, ct)));

        entries.MapPost(
                "/",
                async (DailyEntryRequest request, DailyEntryService service, CancellationToken ct) =>
                {
                    var created = await service.CreateAsync(request, ct);
                    return Results.Created($"/api/daily/entries/{created.Id}", created);
                })
            .WithValidation<DailyEntryRequest>();

        entries.MapPut(
                "/{id:guid}",
                async (Guid id, DailyEntryRequest request, DailyEntryService service, CancellationToken ct) =>
                    Results.Ok(await service.UpdateAsync(id, request, ct)))
            .WithValidation<DailyEntryRequest>();

        entries.MapDelete(
            "/{id:guid}",
            async (Guid id, DailyEntryService service, CancellationToken ct) =>
            {
                await service.DeleteAsync(id, ct);
                return Results.NoContent();
            });
    }
}
