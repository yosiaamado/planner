using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Bills;
using Planner.Application.Calculation;
using Planner.Domain.Bills;
using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Dashboard;

public sealed class DashboardService(CashflowInputLoader loader, IAppClock clock, IAppDbContext db, BillService billService)
    : IApplicationService
{
    private const int ProjectionMonthsAhead = 12;

    public async Task<DashboardResponse> GetAsync(CancellationToken ct)
    {
        var today = clock.Today;
        var cur = clock.CurrentMonth;
        var (input, platforms) = await loader.LoadAsync(CashflowMode.Proyeksi, null, ct);

        var proyeksi = CashflowEngine.Compute(input);
        var rencana = CashflowEngine.Compute(input with { Mode = CashflowMode.Rencana });
        var realisasi = CashflowEngine.Compute(input with { Mode = CashflowMode.Realisasi });

        var saldoSekarang = await CurrentCashAsync(input.SaldoAwal, today, platforms, ct);
        var rencanaNow = rencana.Months.FirstOrDefault(m => m.Month == cur);
        var realisasiNow = realisasi.Months.FirstOrDefault(m => m.Month == cur);
        var bills = await billService.GetMonthAsync(cur, ct);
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
                bills.Items.Where(b => b.Jenis == Jenis.CicilanUtang).Sum(b => b.Sisa),
                sisaCicilanKeDepan),
            new DashboardTabunganAman(proyeksiNow?.ExpectedTabungan ?? 0, proyeksi.Months[^1].TabunganAmanKumulatif));
    }

    private static DashboardTotals Totals(MonthResult? month) =>
        month is null ? new DashboardTotals(0, 0, 0) : new DashboardTotals(month.Masuk, month.Keluar, month.Sisa);

    private async Task<long> CurrentCashAsync(long saldoAwal, DateOnly today, IReadOnlyList<PlatformInfo> platforms, CancellationToken ct)
    {
        var settings = await db.Settings.AsNoTracking().FirstOrDefaultAsync(ct);
        var cutoff = settings?.TanggalSaldoAwal ?? today;
        var totals = await db.Transactions.AsNoTracking()
            .Where(t => t.Tanggal > cutoff && t.Tanggal <= today)
            .GroupBy(t => t.PlatformId)
            .Select(g => new { PlatformId = g.Key, Sum = g.Sum(t => t.Nominal) })
            .ToListAsync(ct);
        var jenisById = platforms.ToDictionary(p => p.Id, p => p.Jenis);
        return saldoAwal + totals.Sum(t => jenisById[t.PlatformId].IsIncome() ? t.Sum : -t.Sum);
    }

    private async Task<long> SisaCicilanSetelahAsync(YearMonth cur, CancellationToken ct) =>
        await (from i in db.PlanItems.AsNoTracking()
               join p in db.Platforms.AsNoTracking() on i.PlatformId equals p.Id
               where p.Jenis == Jenis.CicilanUtang && i.Bulan > cur
               select i.Nominal).SumAsync(ct);
}
