using Planner.Domain.Common;

namespace Planner.Domain.Simulation;

public sealed record ScenarioOverride(Guid PlatformId, YearMonth Bulan, long Nominal);

public sealed record ScenarioExtraLine(string Label, YearMonth Bulan, long Nominal);

public sealed record ScenarioScale(long RefPokok, long RefCair, long RefCicilan);

// Institusi: either (Cair, Cicilan) given directly or Scale set; Pribadi: Cair, TotalKembali, JadwalKembali.
public sealed record ScenarioLoan(
    LoanTipe Tipe,
    string Nama,
    YearMonth BulanCair,
    long? Pokok = null,
    long? Cair = null,
    long? Cicilan = null,
    ScenarioScale? Scale = null,
    int? TenorBulan = null,
    YearMonth? BulanCicilanPertama = null,
    long? TotalKembali = null,
    IReadOnlyList<(YearMonth Bulan, long Nominal)>? JadwalKembali = null,
    Guid? PlatformCairId = null,
    Guid? PlatformCicilanId = null);

public sealed record ScenarioInput(
    string? Nama,
    IReadOnlyList<Guid> ExcludeLoanIds,
    IReadOnlyList<Guid> IncludeLoanIds,
    IReadOnlyList<Guid> ExcludePlatformIds,
    IReadOnlyList<ScenarioOverride> Overrides,
    IReadOnlyList<ScenarioExtraLine> ExtraIncome,
    IReadOnlyList<ScenarioExtraLine> ExtraExpense,
    IReadOnlyList<ScenarioLoan> Loans);
