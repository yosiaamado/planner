using Planner.Application.Export;
using Planner.Infrastructure.Export;

namespace Planner.Api.Endpoints;

public sealed class ExportEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/export").WithTags("Export");

        group.MapGet(
            "/transactions.csv",
            async (string? from, string? to, CsvExporter exporter, CancellationToken ct) =>
            {
                var (parsedFrom, parsedTo) = ExportQuery.ParseRange(from, to);
                return ToResult(await exporter.ExportTransactionsAsync(parsedFrom, parsedTo, ct));
            });

        group.MapGet(
            "/balance-adjustments.csv",
            async (string? from, string? to, CsvExporter exporter, CancellationToken ct) =>
            {
                var (parsedFrom, parsedTo) = ExportQuery.ParseRange(from, to);
                return ToResult(await exporter.ExportBalanceAdjustmentsAsync(parsedFrom, parsedTo, ct));
            });

        group.MapGet(
            "/ai-context.md",
            async (string? from, string? to, string? txFrom, string? txTo, AiMarkdownExporter exporter, CancellationToken ct) =>
                ToResult(await exporter.ExportAsync(from, to, txFrom, txTo, ct)));

        group.MapGet(
            "/workbook.xlsx",
            async (string? mode, WorkbookExporter exporter, CancellationToken ct) => ToResult(await exporter.ExportAsync(mode, ct)));

        group.MapGet(
            "/backup.json",
            async (BackupExporter exporter, CancellationToken ct) => ToResult(await exporter.ExportAsync(ct)));
    }

    private static IResult ToResult(ExportFile file) => Results.File(file.Content, file.ContentType, file.FileName);
}
