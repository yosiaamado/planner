using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Application.Plans;
using Planner.Application.Platforms;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.FixedCosts;

/// <summary>
/// A fixed cost is a platform whose plan cells are filled from its first month to the last month a plan may have,
/// so every balance, bill and simulation reads it like any other plan item and single months stay editable in Rencana.
/// </summary>
public sealed class FixedCostService(
    IAppDbContext db, BudgetCycle cycle, PlatformService platforms, PlanService plans) : IApplicationService
{
    public async Task<FixedCostsResponse> ListAsync(CancellationToken ct)
    {
        var current = await cycle.CurrentMonthAsync(ct);
        var last = await LastMonthAsync(current, ct);
        var rows = await Active().OrderBy(p => p.SortOrder).ThenBy(p => p.Name).ToListAsync(ct);
        var ids = rows.Select(p => p.Id).ToList();
        var cells = (await db.PlanItems.AsNoTracking()
                .Where(i => ids.Contains(i.PlatformId) && i.Bulan >= current && i.Bulan <= last)
                .Select(i => new { i.PlatformId, i.Bulan, i.Nominal }).ToListAsync(ct))
            .ToLookup(i => i.PlatformId);
        return new FixedCostsResponse(current, last, rows
            .Select(p => ToDto(p, cells[p.Id].ToDictionary(c => c.Bulan, c => c.Nominal), current, last)).ToList());
    }

    public async Task<FixedCostDto> CreateAsync(CreateFixedCostRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var created = await platforms.CreateAsync(
            new PlatformRequest(request.Name, Jenis.BiayaTetap, request.Aliases, request.Warna, request.Catatan, null, request.TanggalJatuhTempo), ct);
        await FillAsync(created.Id, request.Nominal!.Value, request.Mulai!.Value, ct);
        await tx.CommitAsync(ct);
        return await GetAsync(created.Id, ct);
    }

    public async Task<FixedCostDto> UpdateAsync(Guid id, UpdateFixedCostRequest request, CancellationToken ct)
    {
        var platform = await Active().FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException("Biaya tetap tidak ditemukan.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await platforms.UpdateAsync(
            id,
            new PlatformRequest(
                request.Name, Jenis.BiayaTetap, platform.Aliases, platform.Warna, platform.Catatan, platform.SortOrder, request.TanggalJatuhTempo),
            ct);
        if (request.Nominal is { } nominal)
        {
            await FillAsync(id, nominal, request.Mulai!.Value, ct);
        }

        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    private IQueryable<Platform> Active() => db.Platforms.AsNoTracking().Where(p => p.IsActive && p.Jenis == Jenis.BiayaTetap);

    private async Task<FixedCostDto> GetAsync(Guid id, CancellationToken ct) => (await ListAsync(ct)).Items.Single(i => i.PlatformId == id);

    private async Task FillAsync(Guid id, long nominal, YearMonth mulai, CancellationToken ct)
    {
        var last = await LastMonthAsync(await cycle.CurrentMonthAsync(ct), ct);
        await plans.FillAsync(new FillPlanRequest(id, mulai, last < mulai ? mulai : last, nominal, false), ct);
    }

    private async Task<YearMonth> LastMonthAsync(YearMonth current, CancellationToken ct) =>
        MonthBounds.Max(await db.Settings.AsNoTracking().Select(s => (YearMonth?)s.BulanMulaiRencana).FirstOrDefaultAsync(ct) ?? current);

    private static FixedCostDto ToDto(Platform p, Dictionary<YearMonth, long> cells, YearMonth current, YearMonth last)
    {
        // The plan's last month can be moved by the plan start setting, so what counts as "from now on" is judged ten years out.
        var horizon = current.AddMonths(120) < last ? current.AddMonths(120) : last;
        var now = cells.GetValueOrDefault(current);
        var later = cells.GetValueOrDefault(horizon);
        var since = horizon;
        while (since > current && cells.GetValueOrDefault(since.AddMonths(-1)) == later)
        {
            since = since.AddMonths(-1);
        }

        return new FixedCostDto(
            p.Id, p.Name, now, now == later ? null : new FixedCostChangeDto(since, later), p.TanggalJatuhTempo);
    }
}
