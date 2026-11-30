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
    IReadOnlyDictionary<Guid, long> ByPlatform);

public sealed record CashflowResult(YearMonth StartMonth, YearMonth EndMonth, IReadOnlyList<MonthResult> Months);
