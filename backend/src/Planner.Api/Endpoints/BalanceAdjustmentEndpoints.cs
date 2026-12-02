using System.Globalization;
using Planner.Api.Http;
using Planner.Application.BalanceAdjustments;
using Planner.Application.Common;

namespace Planner.Api.Endpoints;

public sealed class BalanceAdjustmentEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/balance-adjustments").WithTags("BalanceAdjustments");

        group.MapGet(
            "/",
            async (BalanceAdjustmentService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)));

        group.MapGet(
            "/preview",
            async (string? tanggal, string? saldoNyata, BalanceAdjustmentService service, CancellationToken ct) =>
                Results.Ok(await service.PreviewAsync(ParseDate(tanggal), ParseSaldo(saldoNyata), ct)));

        group.MapPost(
                "/",
                async (CreateBalanceAdjustmentRequest request, BalanceAdjustmentService service, CancellationToken ct) =>
                {
                    var result = await service.CreateAsync(request, ct);
                    return Results.Created($"/api/balance-adjustments/{result.Id}", result);
                })
            .WithValidation<CreateBalanceAdjustmentRequest>();

        group.MapDelete(
            "/{id:guid}",
            async (Guid id, BalanceAdjustmentService service, CancellationToken ct) =>
            {
                await service.DeleteAsync(id, ct);
                return Results.NoContent();
            });
    }

    private static DateOnly? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw QueryParsing.Invalid("tanggal", "Format tanggal harus yyyy-MM-dd.");
    }

    private static long? ParseSaldo(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var saldo)
            ? saldo
            : throw QueryParsing.Invalid("saldoNyata", "Saldo nyata harus berupa bilangan bulat.");
    }
}
