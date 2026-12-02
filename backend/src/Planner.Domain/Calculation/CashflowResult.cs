using Planner.Domain.Common;

namespace Planner.Domain.Calculation;

public sealed record MonthResult(
    YearMonth Month,
    long Masuk,
    long Keluar,
    long Sisa,
    long Saldo,
    long TabunganAmanKumulatif,
    long ExpectedTabungan,
    long TabunganSesuaiTarget,
    long SisaCicilanKeDepan,
    MonthStatus Status,
    IReadOnlyDictionary<Jenis, long> ByJenis,
    IReadOnlyDictionary<Guid, long> ByPlatform,
    long Penyesuaian = 0,
    long MutasiTabungan = 0,
    long Tabungan = 0,
    long TotalAset = 0,
    long MutasiJoinPlan = 0,
    long JoinPlan = 0);

public sealed record CashflowResult(YearMonth StartMonth, YearMonth EndMonth, IReadOnlyList<MonthResult> Months);
