using Planner.Domain.Calculation;
using Planner.Domain.Common;

namespace Planner.Domain.Simulation;

public enum ScenarioLineSource
{
    Platform,
    Scenario,
}

public sealed record ScenarioLine(string Label, Jenis Jenis, long Nominal, ScenarioLineSource Source);

public sealed record ScenarioMonth(
    YearMonth Bulan,
    long Masuk,
    long Keluar,
    long Saldo,
    MonthStatus Status,
    IReadOnlyDictionary<Jenis, long> ByJenis,
    IReadOnlyList<ScenarioLine> Lines,
    /// <summary>What was really received or paid, per jenis. Already part of <see cref="ByJenis"/>.</summary>
    IReadOnlyDictionary<Jenis, long> Terbayar,
    long Penyesuaian,
    /// <summary>Money moved out of the main balance into savings and shared plans.</summary>
    long KeTabungan);

public sealed record MonthSaldo(YearMonth Bulan, long Saldo);

public sealed record LoanCost(string Nama, long Biaya);

public sealed record LoanInstalment(string Nama, long CicilanPerBulan, double PersenGaji);

public sealed record ResolvedLoan(string Nama, long Pokok, long Cair, long Cicilan);

public sealed record ScenarioResult(
    IReadOnlyList<ScenarioMonth> Months,
    MonthSaldo SaldoTerendah,
    int BulanMinus,
    int BulanDiBawahBuffer,
    long TotalBiayaUtang,
    IReadOnlyList<LoanCost> BiayaPerPinjaman,
    IReadOnlyList<LoanInstalment> Cicilan,
    MonthSaldo SaldoAkhir,
    IReadOnlyList<ResolvedLoan> Loans);
