using Planner.Domain.Calculation;
using Planner.Domain.Common;

namespace Planner.Application.Summary;

public sealed record SelisihDto(long Masuk, long Keluar, long Sisa);

public sealed record MonthRowDto(
    YearMonth Bulan,
    long Masuk,
    long Keluar,
    long Sisa,
    long Saldo,
    long TabunganAmanKumulatif,
    long ExpectedTabungan,
    long TabunganSesuaiTarget,
    long SisaCicilanKeDepan,
    MonthStatus Status,
    IReadOnlyDictionary<string, long> ByJenis,
    SelisihDto? SelisihRealisasiRencana,
    long Penyesuaian,
    long MutasiTabungan,
    long Tabungan,
    long TotalAset,
    long MutasiJoinPlan,
    long JoinPlan)
{
    public static MonthRowDto From(MonthResult month, SelisihDto? selisih) => new(
        month.Month,
        month.Masuk,
        month.Keluar,
        month.Sisa,
        month.Saldo,
        month.TabunganAmanKumulatif,
        month.ExpectedTabungan,
        month.TabunganSesuaiTarget,
        month.SisaCicilanKeDepan,
        month.Status,
        month.ByJenis.ToDictionary(kv => SnakeCase.From(kv.Key.ToString()), kv => kv.Value),
        selisih,
        month.Penyesuaian,
        month.MutasiTabungan,
        month.Tabungan,
        month.TotalAset,
        month.MutasiJoinPlan,
        month.JoinPlan);
}

public sealed record SummaryResponse(
    CashflowMode Mode,
    YearMonth CurrentMonth,
    YearMonth RangeStart,
    YearMonth RangeEnd,
    long BufferMinimum,
    IReadOnlyList<MonthRowDto> Rows);

public sealed record PlatformMonthCell(long Rencana, long Realisasi, long Selisih);

public sealed record SummaryPlatformDto(
    Guid PlatformId,
    string Name,
    Jenis Jenis,
    bool IsActive,
    IReadOnlyDictionary<YearMonth, PlatformMonthCell> Months,
    DailyKind? DailyLink);
