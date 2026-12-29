using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Calculation;

public sealed record PlatformInfo(Guid Id, string Name, Jenis Jenis, bool IsActive, int SortOrder);

public sealed class CashflowInputLoader(IAppDbContext db, IAppClock clock, Planner.Application.Daily.DailyLinkResolver dailyLinks, BudgetCycle cycle) : IApplicationService
{
    public async Task<(CashflowInput Input, IReadOnlyList<PlatformInfo> Platforms)> LoadAsync(
        CashflowMode mode,
        YearMonth? requestedEnd,
        CancellationToken ct)
    {
        var current = await cycle.CurrentMonthAsync(ct);
        var settings = await db.Settings.AsNoTracking().FirstOrDefaultAsync(ct)
            ?? new UserSettings
            {
                TanggalSaldoAwal = clock.Today,
                BulanMulaiRencana = current,
            };

        var platforms = await db.Platforms.AsNoTracking()
            .OrderBy(p => p.SortOrder).ThenBy(p => p.Name)
            .Select(p => new PlatformInfo(p.Id, p.Name, p.Jenis, p.IsActive, p.SortOrder))
            .ToListAsync(ct);

        var plans = await db.PlanItems.AsNoTracking()
            .GroupBy(i => new { i.PlatformId, i.Bulan })
            .Select(g => new MonthAmount(g.Key.PlatformId, g.Key.Bulan, g.Sum(i => i.Nominal)))
            .ToListAsync(ct);

        var start = settings.BulanMulaiRencana;
        var actuals = await db.Transactions.AsNoTracking()
            .Where(t => t.BulanAnggaran >= start)
            .GroupBy(t => new { t.PlatformId, t.BulanAnggaran })
            .Select(g => new MonthAmount(g.Key.PlatformId, g.Key.BulanAnggaran, g.Sum(t => t.Nominal)))
            .ToListAsync(ct);

        var adjustments = await db.BalanceAdjustments.AsNoTracking()
            .Where(a => a.BulanAnggaran >= start)
            .GroupBy(a => a.BulanAnggaran)
            .Select(g => new BalanceAdjustmentAmount(g.Key, g.Sum(a => a.Selisih)))
            .ToListAsync(ct);

        var dailyExpense = (await dailyLinks.GetPersistedAsync(ct)).Expense;
        var paid = (await db.BillAdjustments.AsNoTracking()
                .Where(a => a.Tipe == BillAdjustment.TandaiLunas && a.PlatformId != dailyExpense)
                .Select(a => new { a.PlatformId, a.Bulan })
                .ToListAsync(ct))
            .Select(a => (a.PlatformId, a.Bulan))
            .ToHashSet();
        var checks = await db.PlanChecks.AsNoTracking().Select(c => new { c.PlatformId, c.Bulan }).ToListAsync(ct);
        foreach (var check in checks.Where(c => c.PlatformId is { } id && id != dailyExpense))
        {
            paid.Add((check.PlatformId!.Value, check.Bulan));
        }

        var savingsPaid = checks.Where(c => c.PlatformId is null).Select(c => c.Bulan).ToHashSet();
        var savingsPlans = await db.SavingsPlans.AsNoTracking().Select(p => new SavingsPlanAmount(p.Bulan, p.Nominal)).ToListAsync(ct);
        var savingsBefore = await db.SavingsEntries.AsNoTracking()
            .Where(e => e.BulanAnggaran < start)
            .SumAsync(e => (long?)(e.Tipe == SavingsTipe.Setor ? e.Nominal : -e.Nominal), ct) ?? 0;
        var savingsActuals = await db.SavingsEntries.AsNoTracking()
            .Where(e => e.BulanAnggaran >= start)
            .GroupBy(e => e.BulanAnggaran)
            .Select(g => new SavingsActualAmount(
                g.Key,
                g.Sum(e => e.Tipe == SavingsTipe.Setor ? e.Nominal : 0),
                g.Sum(e => e.Tipe == SavingsTipe.Tarik ? e.Nominal : 0)))
            .ToListAsync(ct);
        var joinPlanBefore = await db.JoinPlanEntries.AsNoTracking()
            .Where(e => e.BulanAnggaran < start)
            .SumAsync(e => (long?)(e.Tipe == SavingsTipe.Setor ? e.Nominal : -e.Nominal), ct) ?? 0;
        var joinPlanActuals = await db.JoinPlanEntries.AsNoTracking()
            .Where(e => e.BulanAnggaran >= start)
            .GroupBy(e => e.BulanAnggaran)
            .Select(g => new JoinPlanActualAmount(
                g.Key,
                g.Sum(e => e.Tipe == SavingsTipe.Setor ? e.Nominal : 0),
                g.Sum(e => e.Tipe == SavingsTipe.Tarik ? e.Nominal : 0)))
            .ToListAsync(ct);

        var input = new CashflowInput(
            start,
            current,
            requestedEnd,
            settings.SaldoAwal,
            settings.BufferMinimum,
            settings.TargetTabunganPerBulan,
            mode,
            platforms.Select(p => new PlatformRef(p.Id, p.Name, p.Jenis)).ToList(),
            plans,
            actuals,
            paid,
            adjustments,
            settings.SaldoAwalTabungan + savingsBefore,
            savingsPlans,
            savingsActuals,
            savingsPaid,
            joinPlanBefore,
            joinPlanActuals,
            DailyExpenseId: dailyExpense);
        return (input, platforms);
    }
}
