using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Application.Daily;
using Planner.Application.Loans;
using Planner.Application.Platforms;
using Planner.Domain.Bills;
using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Bills;

public sealed class BillService(IAppDbContext db, IAppClock clock, ICurrentUser currentUser, ILoanAutoStatus autoStatus, DailyLinkResolver dailyLinks, BudgetCycle cycle)
    : IApplicationService
{
    public async Task<BillsResponse> GetMonthAsync(YearMonth? bulan, CancellationToken ct)
    {
        var month = bulan ?? await cycle.CurrentMonthAsync(ct);
        var items = await LoadItemsAsync(month, null, ct);
        var withPlan = items.Where(i => i.Rencana > 0).ToList();
        var paid = withPlan.Count(i => i.Status is BillStatus.Lunas or BillStatus.LebihBayar);
        return new BillsResponse(
            month, items, new BillSummaryDto(withPlan.Count, paid, paid == withPlan.Count ? "lunas" : "belum_lunas"));
    }

    /// <summary>Bills of the month before <paramref name="current"/> that are still open, so a new payday never hides them.</summary>
    public async Task<IReadOnlyList<BillItemDto>> GetArrearsAsync(YearMonth current, CancellationToken ct)
    {
        var previous = current.AddMonths(-1);
        var start = await db.Settings.AsNoTracking().Select(s => (YearMonth?)s.BulanMulaiRencana).FirstOrDefaultAsync(ct);
        return start is null || previous < start
            ? []
            : (await LoadItemsAsync(previous, null, ct)).Where(b => b.Status is BillStatus.BelumBayar or BillStatus.Sebagian).ToList();
    }

    /// <summary>Open bills whose due day has passed, for active platforms that have one. The due day itself is not late yet.</summary>
    public async Task<IReadOnlyList<OverdueBillDto>> GetOverdueAsync(CancellationToken ct)
    {
        var dueDays = await db.Platforms.AsNoTracking()
            .Where(p => p.IsActive && p.TanggalJatuhTempo != null)
            .ToDictionaryAsync(p => p.Id, p => p.TanggalJatuhTempo!.Value, ct);
        if (dueDays.Count == 0)
        {
            return [];
        }

        var current = await cycle.CurrentMonthAsync(ct);
        return (await GetArrearsAsync(current, ct)).Concat(await LoadItemsAsync(current, null, ct))
            .Where(b => b.Status is BillStatus.BelumBayar or BillStatus.Sebagian && dueDays.ContainsKey(b.PlatformId))
            .Select(b => new OverdueBillDto(b.PlatformId, b.PlatformName, b.Bulan, StatusRencanaCalculator.DueDate(b.Bulan, dueDays[b.PlatformId]), b.Sisa))
            .Where(b => b.JatuhTempo < clock.Today)
            .OrderBy(b => b.JatuhTempo)
            .ToList();
    }

    public async Task<BillItemDto?> GetItemAsync(Guid platformId, YearMonth bulan, CancellationToken ct) =>
        (await LoadItemsAsync(bulan, platformId, ct)).FirstOrDefault();

    public async Task<BillItemDto> MarkPaidAsync(MarkPaidRequest request, CancellationToken ct)
    {
        var platform = await db.RequireAsync(request.PlatformId!.Value, ct);
        var bulan = request.Bulan!.Value;
        if ((await dailyLinks.GetPersistedAsync(ct)).Expense == platform.Id)
        {
            throw new DomainException(ErrorCodes.DailyPlatformNotBill, "Platform Daily Budget bukan tagihan.");
        }

        if (!platform.Jenis.IsBill())
        {
            throw new DomainException(ErrorCodes.PlatformJenisMismatch, "Hanya platform tagihan yang bisa ditandai lunas.");
        }

        if (bulan > await cycle.CurrentMonthAsync(ct))
        {
            throw new DomainException(ErrorCodes.AdjustmentFutureMonth, "Bulan yang belum berjalan tidak bisa ditandai lunas.");
        }

        if (!await db.PlanItems.AnyAsync(i => i.PlatformId == platform.Id && i.Bulan == bulan, ct))
        {
            throw new DomainException(ErrorCodes.NoBill, "Tidak ada tagihan pada bulan ini.");
        }

        if (await db.BillAdjustments.AnyAsync(a => a.PlatformId == platform.Id && a.Bulan == bulan && a.Tipe == BillAdjustment.TandaiLunas, ct))
        {
            throw new DomainException(ErrorCodes.AdjustmentExists, "Tagihan ini sudah ditandai lunas.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.BillAdjustments.Add(new BillAdjustment
        {
            UserId = currentUser.UserId,
            PlatformId = platform.Id,
            Bulan = bulan,
            Catatan = request.Catatan,
            CreatedAt = clock.Now,
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new DomainException(ErrorCodes.AdjustmentExists, "Tagihan ini sudah ditandai lunas.");
        }

        await autoStatus.ReevaluateForPlatformAsync(platform.Id, ct);
        await tx.CommitAsync(ct);
        return (await GetItemAsync(platform.Id, bulan, ct))!;
    }

    public async Task UnmarkPaidAsync(Guid adjustmentId, CancellationToken ct)
    {
        var adjustment = await db.BillAdjustments.FirstOrDefaultAsync(a => a.Id == adjustmentId, ct)
            ?? throw new NotFoundException();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.BillAdjustments.Remove(adjustment);
        await db.SaveChangesAsync(ct);
        await autoStatus.ReevaluateForPlatformAsync(adjustment.PlatformId, ct);
        await tx.CommitAsync(ct);
    }

    private async Task<List<BillItemDto>> LoadItemsAsync(YearMonth month, Guid? onlyPlatform, CancellationToken ct)
    {
        var dailyExpense = (await dailyLinks.GetPersistedAsync(ct)).Expense;
        var platforms = await db.Platforms.AsNoTracking()
            .Where(p => (onlyPlatform == null || p.Id == onlyPlatform)
                        && p.Id != dailyExpense
                        && (p.Jenis == Jenis.BiayaTetap || p.Jenis == Jenis.PengeluaranRutin || p.Jenis == Jenis.CicilanUtang))
            .ToListAsync(ct);
        var plans = await db.PlanItems.AsNoTracking().Where(i => i.Bulan == month)
            .GroupBy(i => i.PlatformId).Select(g => new { g.Key, Sum = g.Sum(i => i.Nominal) })
            .ToDictionaryAsync(x => x.Key, x => x.Sum, ct);
        var actuals = await db.Transactions.AsNoTracking().Where(t => t.BulanAnggaran == month)
            .GroupBy(t => t.PlatformId).Select(g => new { g.Key, Sum = g.Sum(t => t.Nominal) })
            .ToDictionaryAsync(x => x.Key, x => x.Sum, ct);
        var adjustments = (await db.BillAdjustments.AsNoTracking()
                .Where(a => a.Bulan == month && a.Tipe == BillAdjustment.TandaiLunas).ToListAsync(ct))
            .ToDictionary(a => a.PlatformId);

        var items = new List<BillItemDto>();
        foreach (var p in platforms.OrderBy(p => p.Jenis).ThenBy(p => p.SortOrder).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
        {
            var rencana = plans.GetValueOrDefault(p.Id);
            var realisasi = actuals.GetValueOrDefault(p.Id);
            adjustments.TryGetValue(p.Id, out var adjustment);
            var evaluation = BillStatusCalculator.Evaluate(rencana, realisasi, adjustment is not null);
            if (evaluation is null)
            {
                continue;
            }

            items.Add(new BillItemDto(
                p.Id, p.Name, p.Jenis, month, rencana, realisasi, evaluation.Sisa, evaluation.Lebih, evaluation.Status,
                adjustment is null ? null : new ManualLunasDto(adjustment.Id, adjustment.Catatan, JakartaTime.ToLocal(adjustment.CreatedAt))));
        }

        return items;
    }
}
