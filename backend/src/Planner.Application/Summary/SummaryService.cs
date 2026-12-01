using Planner.Application.Abstractions;
using Planner.Application.Calculation;
using Planner.Application.Daily;
using Planner.Application.DailyReports;
using Planner.Domain.Calculation;
using Planner.Domain.Common;

namespace Planner.Application.Summary;

public sealed class SummaryService(CashflowInputLoader loader, DailyLinkResolver dailyLinks) : IApplicationService
{
    public async Task<SummaryResponse> GetAsync(string? mode, string? from, string? to, CancellationToken ct)
    {
        var query = SummaryQuery.Parse(mode, from, to);
        var (input, _) = await loader.LoadAsync(query.Mode, query.To, ct);
        SummaryQuery.EnsureRangeAllowed(input.StartMonth, query.To);

        var selected = CashflowEngine.Compute(input);
        var rencana = CashflowEngine.Compute(input with { Mode = CashflowMode.Rencana }).Months.ToDictionary(m => m.Month);
        var realisasi = CashflowEngine.Compute(input with { Mode = CashflowMode.Realisasi }).Months.ToDictionary(m => m.Month);

        var rangeStart = query.From is { } f && f > selected.StartMonth ? f : selected.StartMonth;
        var rangeEnd = query.To ?? selected.EndMonth;
        var rows = selected.Months
            .Where(m => m.Month >= rangeStart && m.Month <= rangeEnd)
            .Select(m => MonthRowDto.From(
                m,
                m.Month <= input.CurrentMonth ? Selisih(realisasi[m.Month], rencana[m.Month]) : null))
            .ToList();

        return new SummaryResponse(query.Mode, input.CurrentMonth, rangeStart, rangeEnd, input.BufferMinimum, rows);
    }

    public async Task<IReadOnlyList<SummaryPlatformDto>> GetPlatformsAsync(string? mode, string? from, string? to, CancellationToken ct)
    {
        var query = SummaryQuery.Parse(mode, from, to);
        var (input, platforms) = await loader.LoadAsync(CashflowMode.Rencana, query.To, ct);
        SummaryQuery.EnsureRangeAllowed(input.StartMonth, query.To);

        var rencana = CashflowEngine.Compute(input);
        var realisasi = CashflowEngine.Compute(input with { Mode = CashflowMode.Realisasi }).Months.ToDictionary(m => m.Month);
        var rangeStart = query.From is { } f && f > rencana.StartMonth ? f : rencana.StartMonth;
        var rangeEnd = query.To ?? rencana.EndMonth;
        var months = rencana.Months.Where(m => m.Month >= rangeStart && m.Month <= rangeEnd).ToList();

        var links = await dailyLinks.GetPersistedAsync(ct);
        var result = new List<SummaryPlatformDto>();
        foreach (var platform in platforms.OrderBy(p => (int)p.Jenis))
        {
            var cells = new Dictionary<YearMonth, PlatformMonthCell>();
            foreach (var month in months)
            {
                var planned = month.ByPlatform.GetValueOrDefault(platform.Id);
                var actual = realisasi[month.Month].ByPlatform.GetValueOrDefault(platform.Id);
                cells[month.Month] = new PlatformMonthCell(planned, actual, actual - planned);
            }

            if (platform.IsActive || cells.Values.Any(c => c.Rencana != 0 || c.Realisasi != 0))
            {
                result.Add(new SummaryPlatformDto(platform.Id, platform.Name, platform.Jenis, platform.IsActive, cells, DailyLinkMarker.For(platform.Id, links)));
            }
        }

        return result;
    }

    private static SelisihDto Selisih(MonthResult realisasi, MonthResult rencana) =>
        new(realisasi.Masuk - rencana.Masuk, realisasi.Keluar - rencana.Keluar, realisasi.Sisa - rencana.Sisa);
}
