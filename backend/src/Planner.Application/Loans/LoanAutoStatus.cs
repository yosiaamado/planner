using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Domain.Bills;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Domain.Loans;

namespace Planner.Application.Loans;

// aktif <-> lunas follows the bill status of every instalment month on the loan's cicilan platform.
public sealed class LoanAutoStatus(IAppDbContext db, IAppClock clock) : ILoanAutoStatus, IApplicationService
{
    public async Task ReevaluateForPlatformAsync(Guid platformId, CancellationToken ct)
    {
        var loans = await db.Loans
            .Where(l => l.PlatformCicilanId == platformId && (l.Status == LoanStatus.Aktif || l.Status == LoanStatus.Lunas))
            .ToListAsync(ct);
        foreach (var loan in loans)
        {
            await ApplyAsync(loan, ct);
        }

        if (loans.Count > 0)
        {
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task ReevaluateLoanAsync(Loan loan, CancellationToken ct)
    {
        if (loan.Status is LoanStatus.Aktif or LoanStatus.Lunas)
        {
            await ApplyAsync(loan, ct);
            await db.SaveChangesAsync(ct);
        }
    }

    private async Task ApplyAsync(Loan loan, CancellationToken ct)
    {
        var months = LoanMath.Schedule(LoanSpecs.From(loan)).Select(r => r.Bulan).ToList();
        var paid = months.Count > 0 && await AllPaidAsync(loan.PlatformCicilanId, months, ct);
        if (paid && loan.Status == LoanStatus.Aktif)
        {
            loan.Status = LoanStatus.Lunas;
            loan.UpdatedAt = clock.Now;
        }
        else if (!paid && loan.Status == LoanStatus.Lunas)
        {
            loan.Status = LoanStatus.Aktif;
            loan.UpdatedAt = clock.Now;
        }
    }

    private async Task<bool> AllPaidAsync(Guid platformId, IReadOnlyList<YearMonth> months, CancellationToken ct)
    {
        var first = months.Min();
        var last = months.Max();
        var plans = await db.PlanItems.AsNoTracking()
            .Where(i => i.PlatformId == platformId && i.Bulan >= first && i.Bulan <= last)
            .GroupBy(i => i.Bulan).Select(g => new { g.Key, Sum = g.Sum(i => i.Nominal) })
            .ToDictionaryAsync(x => x.Key, x => x.Sum, ct);
        var actuals = await db.Transactions.AsNoTracking()
            .Where(t => t.PlatformId == platformId && t.BulanAnggaran >= first && t.BulanAnggaran <= last)
            .GroupBy(t => t.BulanAnggaran).Select(g => new { g.Key, Sum = g.Sum(t => t.Nominal) })
            .ToDictionaryAsync(x => x.Key, x => x.Sum, ct);
        var adjusted = (await db.BillAdjustments.AsNoTracking()
                .Where(a => a.PlatformId == platformId && a.Bulan >= first && a.Bulan <= last && a.Tipe == BillAdjustment.TandaiLunas)
                .Select(a => a.Bulan).ToListAsync(ct))
            .ToHashSet();

        return months.All(m =>
            BillStatusCalculator.Evaluate(plans.GetValueOrDefault(m), actuals.GetValueOrDefault(m), adjusted.Contains(m))
                is { Status: BillStatus.Lunas or BillStatus.LebihBayar });
    }
}
