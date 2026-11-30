using Planner.Api.Http;
using Planner.Application.Bills;
using Planner.Domain.Common;

namespace Planner.Api.Endpoints;

public sealed class BillEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/bills").WithTags("Bills");

        group.MapGet("/", async (YearMonth? bulan, BillService service, CancellationToken ct) =>
            Results.Ok(await service.GetMonthAsync(bulan, ct)));

        group.MapPost(
                "/mark-paid",
                async (MarkPaidRequest request, BillService service, CancellationToken ct) =>
                {
                    var item = await service.MarkPaidAsync(request, ct);
                    return Results.Created($"/api/bills?bulan={item.Bulan}", item);
                })
            .WithValidation<MarkPaidRequest>();

        group.MapDelete(
            "/mark-paid/{adjustmentId:guid}",
            async (Guid adjustmentId, BillService service, CancellationToken ct) =>
            {
                await service.UnmarkPaidAsync(adjustmentId, ct);
                return Results.NoContent();
            });
    }
}
