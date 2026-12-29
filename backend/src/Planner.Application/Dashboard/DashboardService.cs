using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Bills;
using Planner.Application.Calculation;
using Planner.Application.Common;
using Planner.Application.Savings;
using Planner.Domain.Bills;
using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Dashboard;

public sealed class DashboardService(
    CashflowInputLoader loader, IAppClock clock, IAppDbContext db, BillService billService, RecordedBalanceCalculator balance,
    SavingsService savings, BudgetCycle cycle)
    : IApplicationService
{
    public const int ProjectionMonthsAhead = 12;

    public async Task<DashboardResponse> GetAsync(CancellationToken ct)
    {
        var today = clock.Today;
        var (input, _) = await loader.LoadAsync(CashflowMode.Proyeksi, null, ct);
        var cur = input.CurrentMonth;

        var proyeksi = CashflowEngine.Compute(input);
        var rencana = CashflowEngine.Compute(input with { Mode = CashflowMode.Rencana });
        var realisasi = CashflowEngine.Compute(input with { Mode = CashflowMode.Realisasi });

        var saldoSekarang = await balance.AtAsync(today, ct);
        var rencanaNow = rencana.Months.FirstOrDefault(m => m.Month == cur);
        var realisasiNow = realisasi.Months.FirstOrDefault(m => m.Month == cur);
        var bills = await billService.GetMonthAsync(cur, ct);
        var tunggakan = await billService.GetArrearsAsync(cur, ct);
        var sisaCicilanKeDepan = await SisaCicilanSetelahAsync(cur, ct);

        var windowEnd = cur.AddMonths(ProjectionMonthsAhead);
        var window = proyeksi.Months.Where(m => m.Month >= cur && m.Month <= windowEnd).ToList();
        var peringatan = window
            .Where(m => m.Saldo < input.BufferMinimum)
            .Select(m => new DashboardPeringatan(m.Saldo < 0 ? PeringatanLevel.Minus : PeringatanLevel.Buffer, m.Month, m.Saldo))
            .ToList();

        var lastCicilan = rencana.Months.LastOrDefault(m => m.ByJenis[Jenis.CicilanUtang] > 0);
        var proyeksiNow = proyeksi.Months.FirstOrDefault(m => m.Month == cur);

        return new DashboardResponse(
            today,
            cur,
            saldoSekarang,
            new DashboardBulanIni(Totals(rencanaNow), Totals(realisasiNow)),
            new DashboardTagihan(bills.Summary.TotalBills, bills.Summary.PaidCount),
            peringatan,
            bills.Items.Where(b => b.Status is BillStatus.BelumBayar or BillStatus.Sebagian).ToList(),
            window.Select(m => new DashboardProyeksiPoint(m.Month, m.Saldo)).ToList(),
            input.BufferMinimum,
            new DashboardBebasUtang(
                lastCicilan?.Month,
                bills.Items.Concat(tunggakan).Where(b => b.Jenis == Jenis.CicilanUtang).Sum(b => b.Sisa),
                sisaCicilanKeDepan),
            new DashboardTabunganAman(proyeksiNow?.ExpectedTabungan ?? 0, proyeksi.Months[^1].TabunganAmanKumulatif),
            await cycle.CutoffAsync(ct),
            await db.BalanceAdjustments.AsNoTracking().MaxAsync(a => (DateOnly?)a.Tanggal, ct),
            await TabunganAsync(saldoSekarang, cur, ct),
            await StatusRencanaAsync(input, rencanaNow, proyeksiNow, today, ct),
            tunggakan);
    }

    private async Task<DashboardTabungan> TabunganAsync(long saldoUtama, YearMonth cur, CancellationToken ct)
    {
        var saldoTabungan = await savings.BalanceAsync(ct);
        var rencana = await db.SavingsPlans.AsNoTracking().Where(p => p.Bulan == cur).SumAsync(p => (long?)p.Nominal, ct) ?? 0;
        var setor = await db.SavingsEntries.AsNoTracking()
            .Where(e => e.Tipe == SavingsTipe.Setor && e.BulanAnggaran == cur).SumAsync(e => (long?)e.Nominal, ct) ?? 0;
        var saldoJoinPlan = await db.JoinPlanEntries.AsNoTracking()
            .SumAsync(e => (long?)(e.Tipe == SavingsTipe.Setor ? e.Nominal : -e.Nominal), ct) ?? 0;
        return new DashboardTabungan(saldoUtama, saldoTabungan, saldoJoinPlan, saldoUtama + saldoTabungan + saldoJoinPlan, rencana, setor);
    }

    private async Task<DashboardStatusRencana?> StatusRencanaAsync(
        CashflowInput input, MonthResult? rencana, MonthResult? proyeksi, DateOnly today, CancellationToken ct)
    {
        if (rencana is null || proyeksi is null)
        {
            return null;
        }

        var cur = input.CurrentMonth;
        var dailyExpense = await db.Settings.AsNoTracking().Select(s => s.DailyExpensePlatformId).FirstOrDefaultAsync(ct);
        var platforms = await db.Platforms.AsNoTracking()
            .Where(p => p.IsActive && p.TanggalJatuhTempo != null && p.Id != dailyExpense)
            .Select(p => new { p.Id, p.Name, p.Jenis, Due = p.TanggalJatuhTempo!.Value })
            .ToListAsync(ct);
        var previous = cur.AddMonths(-1);
        var months = previous < input.StartMonth ? [cur] : new[] { previous, cur };
        var plans = input.Plans.GroupBy(a => (a.PlatformId, a.Month)).ToDictionary(g => g.Key, g => g.Sum(a => a.Nominal));
        var actuals = input.Actuals.GroupBy(a => (a.PlatformId, a.Month)).ToDictionary(g => g.Key, g => g.Sum(a => a.Nominal));
        var candidates = months
            .SelectMany(month => platforms.Select(p => new OverdueCandidate(
                p.Id, p.Name, p.Jenis, month, p.Due, plans.GetValueOrDefault((p.Id, month)), actuals.GetValueOrDefault((p.Id, month)),
                input.PaidAdjustments.Contains((p.Id, month)))))
            .ToList();
        var result = StatusRencanaCalculator.Compute(rencana, proyeksi, candidates, today);
        return new DashboardStatusRencana(
            result.Level, result.LevelDasar, result.Persen, result.Selisih, result.AsetProyeksi, result.AsetRencana,
            result.SaldoProyeksi, result.KeluarRencana,
            result.Terlambat.Select(o => new DashboardTerlambat(o.PlatformId, o.Name, o.Jenis, o.JatuhTempo, o.Rencana, o.Realisasi, o.Sisa, o.Status)).ToList(),
            result.TotalTerlambat);
    }

    private static DashboardTotals Totals(MonthResult? month) =>
        month is null ? new DashboardTotals(0, 0, 0) : new DashboardTotals(month.Masuk, month.Keluar, month.Sisa);

    private async Task<long> SisaCicilanSetelahAsync(YearMonth cur, CancellationToken ct) =>
        await (from i in db.PlanItems.AsNoTracking()
               join p in db.Platforms.AsNoTracking() on i.PlatformId equals p.Id
               where p.Jenis == Jenis.CicilanUtang && i.Bulan > cur
               select i.Nominal).SumAsync(ct);
}
