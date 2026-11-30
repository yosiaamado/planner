using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Loans;

public sealed record ResolvedLoan(
    string Nama,
    LoanTipe Tipe,
    long? Pokok,
    long Cair,
    YearMonth BulanCair,
    long? Cicilan,
    int? TenorBulan,
    YearMonth? BulanCicilanPertama,
    long? TotalKembali,
    IReadOnlyList<LoanRepayment>? JadwalKembali,
    Guid PlatformCairId,
    Guid PlatformCicilanId,
    string? Catatan = null);

// Used by scenario "apply". Both methods join an already-open DB transaction, so the caller can make them atomic.
public interface ILoanProvisioning
{
    // Creates an aktif loan from resolved values, generates its plan items, returns the new loan id.
    // Throws NOT_FOUND / PLATFORM_JENIS_MISMATCH / PLATFORM_ARCHIVED like POST /api/loans.
    Task<Guid> CreateActiveAsync(ResolvedLoan loan, CancellationToken ct);

    // Sets the loans to batal and removes their plan items. Loans already batal are skipped;
    // unknown ids throw NOT_FOUND; a lunas loan throws LOAN_STATUS_TRANSITION.
    Task CancelAsync(IReadOnlyCollection<Guid> loanIds, CancellationToken ct);
}
