using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Bills;
using Planner.Application.Calculation;
using Planner.Application.Common;
using Planner.Application.Daily;
using Planner.Application.Dashboard;
using Planner.Application.Plans;
using Planner.Domain.Bills;
using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Domain.LivingCost;

namespace Planner.Application.LivingCost;

public sealed class LivingCostService(
    IAppDbContext db, IAppClock clock, MonthBoundsGuard bounds, DailyLinkResolver dailyLinks, CashflowInputLoader loader,
    RecordedBalanceCalculator balance, BillService billService)
    : IApplicationService
{
    public async Task<LivingCostResponse> GetAsync(YearMonth? from, YearMonth? to, CancellationToken ct)
    {
        var cur = clock.CurrentMonth;
        var start = from ?? cur;
        var end = to ?? cur.AddMonths(DashboardService.ProjectionMonthsAhead);
        if (end < start)
        {
            throw QueryParsing.Invalid("to", "Bulan akhir tidak boleh sebelum bulan awal.");
        }

        if (start.MonthsUntil(end) >= PlanRules.MaxMonths)
        {
            throw QueryParsing.Invalid("to", "Rentang maksimal 36 bulan.");
        }

        (await bounds.BeginAsync(ct)).NotAfterWindow("from", start).NotAfterWindow("to", end).ThrowIfInvalid();

        if ((await dailyLinks.GetPersistedAsync(ct)).Expense is not { } dailyId)
        {
            return LivingCostResponse.NotConfigured;
        }

        var today = clock.Today;
        var batas = await db.Settings.AsNoTracking().Select(s => (int?)s.TanggalBatasGaji).FirstOrDefaultAsync(ct)
            ?? UserSettings.DefaultTanggalBatasGaji;
        var bulan = PaydayPeriod.MonthOf(today, batas);
        var mulai = PaydayPeriod.For(bulan, batas).Mulai;

        var firstHistory = bulan.AddMonths(-LivingCostCalculator.EstimasiPeriods);
        var planByMonth = await db.PlanItems.AsNoTracking()
            .Where(i => i.PlatformId == dailyId && i.Bulan >= firstHistory && i.Bulan <= bulan)
            .GroupBy(i => i.Bulan)
            .Select(g => new { g.Key, Sum = g.Sum(i => i.Nominal) })
            .ToDictionaryAsync(x => x.Key, x => x.Sum, ct);
        var rencana = planByMonth.GetValueOrDefault(bulan);

        var terpakai = await db.Transactions.AsNoTracking()
            .Where(t => t.PlatformId == dailyId && t.Tanggal >= mulai && t.Tanggal <= today)
            .SumAsync(t => (long?)t.Nominal, ct) ?? 0;
        var pacing = LivingCostCalculator.Pacing(new PacingInput(
            today, batas, rencana, terpakai, await balance.AtAsync(today, ct),
            await UnpaidBillsAsync(cur, dailyId, ct), await SetoranBelumAsync(cur, ct)));

        var historyStart = PaydayPeriod.For(firstHistory, batas).Mulai;
        var spends = (await db.Transactions.AsNoTracking()
                .Where(t => t.PlatformId == dailyId && t.Tanggal >= historyStart && t.Tanggal < mulai)
                .Select(t => new { t.Tanggal, t.Nominal })
                .ToListAsync(ct))
            .Select(t => new DailySpend(t.Tanggal, t.Nominal))
            .ToList();
        var firstTransaction = await db.Transactions.AsNoTracking()
            .Where(t => t.PlatformId == dailyId).MinAsync(t => (DateOnly?)t.Tanggal, ct);
        var estimasi = LivingCostCalculator.Estimasi(bulan, batas, rencana, firstTransaction, spends, planByMonth);

        return new LivingCostResponse(
            dailyId,
            LivingPacingDto.From(pacing),
            estimasi is null ? null : LivingEstimasiDto.From(estimasi),
            estimasi is null ? [] : await PeringatanAsync(dailyId, start < cur ? cur : start, end, estimasi.RataRata, ct));
    }

    private async Task<IReadOnlyList<LivingPeringatanDto>> PeringatanAsync(
        Guid dailyId, YearMonth first, YearMonth last, long estimasi, CancellationToken ct)
    {
        var (input, _) = await loader.LoadAsync(CashflowMode.Proyeksi, last, ct);
        var months = CashflowEngine.Compute(input).Months
            .Where(m => m.Month >= first && m.Month <= last)
            .Select(m => new MonthOutlook(m.Month, m.Masuk, m.Keluar, m.ByPlatform.GetValueOrDefault(dailyId), m.MutasiTabungan));
        return LivingCostCalculator.Peringatan(months, estimasi).Select(LivingPeringatanDto.From).ToList();
    }

    private async Task<long> UnpaidBillsAsync(YearMonth cur, Guid dailyId, CancellationToken ct) =>
        (await billService.GetMonthAsync(cur, ct)).Items
            .Where(b => b.PlatformId != dailyId && b.Status is BillStatus.BelumBayar or BillStatus.Sebagian)
            .Sum(b => b.Sisa);

    private async Task<long> SetoranBelumAsync(YearMonth cur, CancellationToken ct)
    {
        if (await db.PlanChecks.AnyAsync(c => c.PlatformId == null && c.Bulan == cur, ct))
        {
            return 0;
        }

        var plan = await db.SavingsPlans.AsNoTracking().Where(p => p.Bulan == cur).SumAsync(p => (long?)p.Nominal, ct) ?? 0;
        var setor = await db.SavingsEntries.AsNoTracking()
            .Where(e => e.Tipe == SavingsTipe.Setor && e.BulanAnggaran == cur).SumAsync(e => (long?)e.Nominal, ct) ?? 0;
        return Math.Max(0, plan - setor);
    }
}
