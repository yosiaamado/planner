using Planner.Domain.Common;

namespace Planner.Domain.Loans;

public sealed record LoanSpec(
    LoanTipe Tipe,
    long Cair,
    YearMonth BulanCair,
    long? Cicilan,
    int? TenorBulan,
    YearMonth? BulanCicilanPertama,
    IReadOnlyList<(YearMonth Bulan, long Nominal)>? JadwalKembali,
    Guid PlatformCairId,
    Guid PlatformCicilanId,
    long? Pokok,
    long? TotalKembali,
    string? Nama = null);
