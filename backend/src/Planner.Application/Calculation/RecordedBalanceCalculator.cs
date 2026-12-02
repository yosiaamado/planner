using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Calculation;

public sealed class RecordedBalanceCalculator(IAppDbContext db, IAppClock clock) : IApplicationService
{
    public async Task<long> AtAsync(DateOnly asOf, CancellationToken ct)
    {
        var settings = await db.Settings.AsNoTracking().FirstOrDefaultAsync(ct);
        var cutoff = settings?.TanggalSaldoAwal ?? clock.Today;
        var transactions = await (from t in db.Transactions.AsNoTracking()
                                  join p in db.Platforms.AsNoTracking() on t.PlatformId equals p.Id
                                  where t.Tanggal > cutoff && t.Tanggal <= asOf
                                  group t.Nominal by p.Jenis into g
                                  select new { Jenis = g.Key, Sum = g.Sum() })
            .ToListAsync(ct);
        var adjustments = await db.BalanceAdjustments.AsNoTracking()
            .Where(a => a.Tanggal > cutoff && a.Tanggal <= asOf)
            .SumAsync(a => (long?)a.Selisih, ct) ?? 0;
        var savings = await db.SavingsEntries.AsNoTracking()
            .Where(e => e.Tanggal > cutoff && e.Tanggal <= asOf)
            .SumAsync(e => (long?)(e.Tipe == SavingsTipe.Setor ? e.Nominal : -e.Nominal), ct) ?? 0;
        var joinPlan = await db.JoinPlanEntries.AsNoTracking()
            .Where(e => e.Tanggal > cutoff && e.Tanggal <= asOf)
            .SumAsync(e => (long?)(e.Tipe == SavingsTipe.Setor ? e.Nominal : -e.Nominal), ct) ?? 0;
        return (settings?.SaldoAwal ?? 0) + transactions.Sum(t => t.Jenis.IsIncome() ? t.Sum : -t.Sum) + adjustments - savings - joinPlan;
    }
}
