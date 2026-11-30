using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;

namespace Planner.Application.History;

public sealed class HistoryService(IAppDbContext db) : IApplicationService
{
    public async Task<HistoryResponse> GetAsync(CancellationToken ct)
    {
        var months = await db.LegacyMonths.AsNoTracking().Include(m => m.Items).OrderBy(m => m.Bulan).ToListAsync(ct);
        var platforms = await db.Platforms.AsNoTracking().ToDictionaryAsync(p => p.Id, ct);

        var result = months.Select(m => new HistoryMonthDto(
            m.Bulan,
            m.Status,
            m.PendapatanBersih,
            m.PendapatanRumus,
            m.Needs,
            m.TotalCicilan,
            m.Items
                .Where(i => platforms.ContainsKey(i.PlatformId))
                .OrderBy(i => platforms[i.PlatformId].SortOrder)
                .ThenBy(i => platforms[i.PlatformId].Name, StringComparer.Ordinal)
                .Select(i => new HistoryItemDto(i.PlatformId, platforms[i.PlatformId].Name, i.Nominal))
                .ToList())).ToList();
        return new HistoryResponse(result);
    }
}
