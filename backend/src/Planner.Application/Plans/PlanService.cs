using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Calculation;
using Planner.Application.Common;
using Planner.Application.Daily;
using Planner.Application.DailyReports;
using Planner.Application.Platforms;
using Planner.Application.Summary;
using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Plans;

public sealed class PlanService(
    IAppDbContext db,
    ICurrentUser currentUser,
    CashflowInputLoader loader,
    MonthBoundsGuard bounds,
    DailyLinkResolver dailyLinks,
    PlanStatusReader statusReader,
    BudgetCycle cycle)
    : IApplicationService
{
    public async Task<PlanGridResponse> GridAsync(YearMonth? from, YearMonth? to, CancellationToken ct)
    {
        var current = await cycle.CurrentMonthAsync(ct);
        var start = from ?? current;
        var end = to ?? current.AddMonths(12);
        if (end < start)
        {
            throw QueryParsing.Invalid("to", "Bulan akhir tidak boleh sebelum bulan awal.");
        }

        if (start.MonthsUntil(end) >= PlanRules.MaxMonths)
        {
            throw QueryParsing.Invalid("to", "Rentang maksimal 36 bulan.");
        }

        (await bounds.BeginAsync(ct)).NotAfterWindow("from", start).NotAfterWindow("to", end).ThrowIfInvalid();

        var months = Enumerable.Range(0, start.MonthsUntil(end) + 1).Select(start.AddMonths).ToList();
        var items = await db.PlanItems.AsNoTracking().Where(i => i.Bulan >= start && i.Bulan <= end).ToListAsync(ct);
        var platforms = await db.Platforms.AsNoTracking().ToListAsync(ct);
        var links = await dailyLinks.GetPersistedAsync(ct);
        var status = await statusReader.LoadAsync(start, end, ct);

        var cellsByPlatform = items.GroupBy(i => i.PlatformId).ToDictionary(
            g => g.Key,
            g => g.GroupBy(i => i.Bulan).ToDictionary(m => m.Key, m => ToCell(m)));

        var groups = new List<PlanGridGroupDto>();
        foreach (var jenis in Enum.GetValues<Jenis>())
        {
            var rows = platforms
                .Where(p => p.Jenis == jenis && p.IsActive)
                .OrderBy(p => p.SortOrder).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .Select(p =>
                {
                    var cells = cellsByPlatform.GetValueOrDefault(p.Id) ?? [];
                    var cellStatus = StatusMap(status, m => status.Platform(p, m));
                    return new PlanGridPlatformDto(
                        p.Id, p.Name, p.IsActive, cells.Values.Sum(c => c.Nominal), cells, DailyLinkMarker.For(p.Id, links), cellStatus);
                })
                .ToList();
            groups.Add(new PlanGridGroupDto(jenis, rows));
        }

        var savingsPlans = await db.SavingsPlans.AsNoTracking().Where(s => s.Bulan >= start && s.Bulan <= end).ToListAsync(ct);
        var tabungan = new PlanGridTabunganDto(
            savingsPlans.Sum(s => s.Nominal),
            savingsPlans.ToDictionary(s => s.Bulan, s => new SavingsPlanCellDto(s.Nominal)),
            StatusMap(status, status.Tabungan));
        return new PlanGridResponse(months, groups, tabungan, await SummaryAsync(start, end, ct));
    }

    public async Task<PlanCellDto> PutCellAsync(PutPlanCellRequest request, CancellationToken ct)
    {
        var bulan = request.Bulan!.Value;
        (await bounds.BeginAsync(ct)).Month("bulan", bulan).ThrowIfInvalid();
        var platform = await db.RequireAsync(request.PlatformId!.Value, ct);
        var nominal = request.Nominal!.Value;
        var items = await db.PlanItems.Where(i => i.PlatformId == platform.Id && i.Bulan == bulan).ToListAsync(ct);
        if (items.Any(i => i.LoanId is not null))
        {
            throw Locked([bulan]);
        }

        var manual = items.FirstOrDefault();
        if (nominal == 0)
        {
            if (manual is not null)
            {
                db.PlanItems.Remove(manual);
            }
        }
        else
        {
            platform.EnsureActive();
            if (manual is null)
            {
                manual = NewItem(platform.Id, bulan, nominal, CleanCatatan(request.Catatan));
                db.PlanItems.Add(manual);
            }
            else
            {
                manual.Nominal = nominal;
                if (request.CatatanProvided)
                {
                    manual.Catatan = CleanCatatan(request.Catatan);
                }
            }
        }

        await db.SaveChangesAsync(ct);
        return new PlanCellDto(nominal, nominal, 0, [], false);
    }

    public async Task<FillPlanResponse> FillAsync(FillPlanRequest request, CancellationToken ct)
    {
        var from = request.From!.Value;
        var to = request.To!.Value;
        (await bounds.BeginAsync(ct)).Month("from", from).Month("to", to).ThrowIfInvalid();
        var platform = await db.RequireAsync(request.PlatformId!.Value, ct);
        var nominal = request.Nominal!.Value;
        var onlyEmpty = request.OnlyEmpty ?? false;

        var items = await db.PlanItems.Where(i => i.PlatformId == platform.Id && i.Bulan >= from && i.Bulan <= to).ToListAsync(ct);
        var lockedMonths = items.Where(i => i.LoanId is not null).Select(i => i.Bulan).Distinct().OrderBy(m => m).ToList();
        if (!onlyEmpty && lockedMonths.Count > 0)
        {
            throw Locked(lockedMonths);
        }

        if (nominal > 0)
        {
            platform.EnsureActive();
        }

        var manualByMonth = items.Where(i => i.LoanId is null).ToDictionary(i => i.Bulan);
        int updated = 0, skipped = 0;
        for (var month = from; month <= to; month = month.AddMonths(1))
        {
            var manual = manualByMonth.GetValueOrDefault(month);
            if (onlyEmpty && (manual is not null || lockedMonths.Contains(month)))
            {
                skipped++;
                continue;
            }

            if (nominal == 0)
            {
                if (manual is not null)
                {
                    db.PlanItems.Remove(manual);
                    updated++;
                }
            }
            else if (manual is null)
            {
                db.PlanItems.Add(NewItem(platform.Id, month, nominal, null));
                updated++;
            }
            else
            {
                manual.Nominal = nominal;
                updated++;
            }
        }

        await db.SaveChangesAsync(ct);
        return new FillPlanResponse(updated, skipped);
    }

    public async Task<CopyMonthResponse> CopyMonthAsync(CopyMonthRequest request, CancellationToken ct)
    {
        var source = request.SourceMonth!.Value;
        var target = request.TargetMonth!.Value;
        (await bounds.BeginAsync(ct)).Month("sourceMonth", source).Month("targetMonth", target).ThrowIfInvalid();
        var overwrite = request.Overwrite ?? false;

        var sourceItems = await db.PlanItems.Where(i => i.Bulan == source && i.LoanId == null).ToListAsync(ct);
        var targetItems = await db.PlanItems.Where(i => i.Bulan == target).ToListAsync(ct);
        var activeIds = (await db.Platforms.AsNoTracking().Where(p => p.IsActive).Select(p => p.Id).ToListAsync(ct)).ToHashSet();
        var lockedTargets = targetItems.Where(i => i.LoanId is not null).Select(i => i.PlatformId).ToHashSet();
        var manualTargets = targetItems.Where(i => i.LoanId is null).ToDictionary(i => i.PlatformId);

        int copied = 0, skipped = 0;
        foreach (var item in sourceItems)
        {
            if (!activeIds.Contains(item.PlatformId) || lockedTargets.Contains(item.PlatformId))
            {
                skipped++;
            }
            else if (manualTargets.TryGetValue(item.PlatformId, out var existing))
            {
                if (!overwrite)
                {
                    skipped++;
                    continue;
                }

                existing.Nominal = item.Nominal;
                existing.Catatan = item.Catatan;
                copied++;
            }
            else
            {
                db.PlanItems.Add(NewItem(item.PlatformId, target, item.Nominal, item.Catatan));
                copied++;
            }
        }

        await db.SaveChangesAsync(ct);
        return new CopyMonthResponse(copied, skipped);
    }

    private async Task<List<PlanSummaryRowDto>> SummaryAsync(YearMonth start, YearMonth end, CancellationToken ct)
    {
        var (input, _) = await loader.LoadAsync(CashflowMode.Rencana, end, ct);
        var rencana = CashflowEngine.Compute(CashflowEngine.AnchorPlan(input)).Months.ToDictionary(m => m.Month);
        var realisasi = CashflowEngine.Compute(input with { Mode = CashflowMode.Realisasi }).Months.ToDictionary(m => m.Month);

        var rows = new List<PlanSummaryRowDto>();
        for (var month = start; month <= end; month = month.AddMonths(1))
        {
            if (!rencana.TryGetValue(month, out var m))
            {
                rows.Add(PlanSummaryRowDto.Empty(month));
                continue;
            }

            MonthResult? real = month <= input.CurrentMonth && realisasi.TryGetValue(month, out var r) ? r : null;
            var selisih = real is null ? null : new SelisihDto(real.Masuk - m.Masuk, real.Keluar - m.Keluar, real.Sisa - m.Sisa);
            var realisasiSisa = real?.Sisa;
            rows.Add(PlanSummaryRowDto.From(MonthRowDto.From(m, selisih), realisasiSisa));
        }

        return rows;
    }

    private static Dictionary<YearMonth, PlanCellStatusDto> StatusMap(PlanStatusData data, Func<YearMonth, PlanCellStatusDto?> cell)
    {
        var map = new Dictionary<YearMonth, PlanCellStatusDto>();
        foreach (var month in data.Months)
        {
            if (cell(month) is { } value)
            {
                map[month] = value;
            }
        }

        return map;
    }

    private static string? CleanCatatan(string? catatan) => string.IsNullOrWhiteSpace(catatan) ? null : catatan.Trim();

    private PlanItem NewItem(Guid platformId, YearMonth bulan, long nominal, string? catatan) => new()
    {
        UserId = currentUser.UserId,
        PlatformId = platformId,
        Bulan = bulan,
        Nominal = nominal,
        Catatan = catatan,
    };

    private static PlanCellDto ToCell(IEnumerable<PlanItem> items)
    {
        var list = items.ToList();
        var manual = list.Where(i => i.LoanId is null).Sum(i => i.Nominal);
        var loan = list.Where(i => i.LoanId is not null).Sum(i => i.Nominal);
        var loanIds = list.Where(i => i.LoanId is not null).Select(i => i.LoanId!.Value).Distinct().ToList();
        return new PlanCellDto(manual + loan, manual, loan, loanIds, loanIds.Count > 0);
    }

    private static DomainException Locked(IEnumerable<YearMonth> months) => new(
        ErrorCodes.PlanLockedByLoan,
        "Sel rencana ini dikelola oleh pinjaman. Ubah lewat halaman Pinjaman.",
        new Dictionary<string, object?> { ["months"] = months.Select(m => m.ToString()).ToList() });
}
