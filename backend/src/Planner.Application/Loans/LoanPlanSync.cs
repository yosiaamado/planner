using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Domain.Loans;

namespace Planner.Application.Loans;

public static class LoanSpecs
{
    public static LoanSpec From(Loan loan) => new(
        loan.Tipe,
        loan.Cair,
        loan.BulanCair,
        loan.Cicilan,
        loan.TenorBulan,
        loan.BulanCicilanPertama,
        loan.JadwalKembali?.Select(r => (r.Bulan, r.Nominal)).ToList(),
        loan.PlatformCairId,
        loan.PlatformCicilanId,
        loan.Pokok,
        loan.TotalKembali,
        loan.Nama);
}

// Plan items exist iff the loan is aktif or lunas; manual items (LoanId null) are never touched.
public sealed class LoanPlanSync(IAppDbContext db) : IApplicationService
{
    // Removes the loan's old items immediately and queues the regenerated ones on the context; the caller saves,
    // inside its own transaction. The delete cannot be deferred to SaveChanges: the unique index on
    // (platform, bulan, loan) would reject an insert that EF orders before the matching delete.
    public async Task SyncAsync(Loan loan, CancellationToken ct)
    {
        await db.PlanItems.Where(i => i.LoanId == loan.Id).ExecuteDeleteAsync(ct);
        if (loan.Status is not (LoanStatus.Aktif or LoanStatus.Lunas))
        {
            return;
        }

        foreach (var item in LoanPlanGenerator.Generate(LoanSpecs.From(loan)))
        {
            db.PlanItems.Add(new PlanItem
            {
                UserId = loan.UserId,
                PlatformId = item.PlatformId,
                Bulan = item.Month,
                Nominal = item.Nominal,
                LoanId = loan.Id,
            });
        }
    }
}
