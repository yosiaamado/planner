using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.Domain.Loans;

namespace Planner.Application.Simulation;

public sealed record ScenarioScaleDto(long? RefPokok, long? RefCair, long? RefCicilan);

public sealed record RepaymentDto(YearMonth? Bulan, long? Nominal);

public sealed record ScenarioLoanDto(
    LoanTipe? Tipe,
    string? Nama,
    long? Pokok,
    long? Cair,
    long? Cicilan,
    ScenarioScaleDto? Scale,
    int? TenorBulan,
    YearMonth? BulanCair,
    YearMonth? BulanCicilanPertama,
    long? TotalKembali,
    List<RepaymentDto>? JadwalKembali,
    Guid? PlatformCairId,
    Guid? PlatformCicilanId);

public sealed record ScenarioOverrideDto(Guid? PlatformId, YearMonth? Bulan, long? Nominal);

public sealed record ScenarioExtraLineDto(string? Label, YearMonth? Bulan, long? Nominal);

public sealed record ScenarioInputDto(
    string? Nama,
    List<Guid>? ExcludeLoanIds,
    List<Guid>? IncludeLoanIds,
    List<Guid>? ExcludePlatformIds,
    List<ScenarioOverrideDto>? Overrides,
    List<ScenarioExtraLineDto>? ExtraIncome,
    List<ScenarioExtraLineDto>? ExtraExpense,
    List<ScenarioLoanDto>? Loans);

public sealed record RunSimulationRequest(List<ScenarioInputDto>? Scenarios);

public sealed record MinimalPrincipalRequest(ScenarioInputDto? Scenario, int? LoanIndex, long? Step, long? MaxPokok, long? Buffer = null);

public sealed record BreakEvenOfferDto(long? Cair, long? Cicilan);

public sealed record BreakEvenRequest(BreakEvenOfferDto? A, BreakEvenOfferDto? B, int? TenorBulan);

public sealed record ApplySimulationRequest(ScenarioInputDto? Scenario, List<int>? LoanIndexes, bool? CancelExcludedLoans);

public sealed record RunSimulationResponse(IReadOnlyList<ScenarioResultDto> Results);

public sealed record ScenarioLineDto(string Label, Jenis Jenis, long Nominal, Domain.Simulation.ScenarioLineSource Source);

public sealed record ScenarioMonthDto(
    YearMonth Bulan,
    long Masuk,
    long Keluar,
    long Saldo,
    MonthStatus Status,
    IReadOnlyDictionary<string, long> ByJenis,
    IReadOnlyList<ScenarioLineDto> Lines,
    IReadOnlyDictionary<string, long> Terbayar,
    long Penyesuaian,
    long KeTabungan);

public sealed record MonthSaldoDto(YearMonth Bulan, long Saldo);

public sealed record ScenarioResultDto(
    IReadOnlyList<ScenarioMonthDto> Months,
    MonthSaldoDto SaldoTerendah,
    int BulanMinus,
    int BulanDiBawahBuffer,
    long TotalBiayaUtang,
    IReadOnlyList<Domain.Simulation.LoanCost> BiayaPerPinjaman,
    IReadOnlyList<Domain.Simulation.LoanInstalment> Cicilan,
    MonthSaldoDto SaldoAkhir,
    IReadOnlyList<Domain.Simulation.ResolvedLoan> Loans);

public sealed record MinimalPrincipalResponse(bool Found, long? Pokok, long? Cair, long? Cicilan, MonthSaldoDto? SaldoTerendah, int Checked);

public sealed record BreakEvenResponse(double? BreakEvenMonths, long CostA, long CostB, CheaperLoan Cheaper);

public sealed record ScenarioSummaryDto(
    MonthSaldoDto SaldoTerendah,
    int BulanMinus,
    int BulanDiBawahBuffer,
    long TotalBiayaUtang,
    MonthSaldoDto SaldoAkhir);
