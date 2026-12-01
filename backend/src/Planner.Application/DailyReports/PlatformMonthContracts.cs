using Planner.Domain.Common;

namespace Planner.Application.DailyReports;

public sealed record DailyEntryDto(
    Guid Id,
    DailyKind Kind,
    DateOnly Tanggal,
    YearMonth Bulan,
    long Nominal,
    string? Catatan,
    Guid CategoryId,
    string CategoryName,
    string CategoryIcon,
    string CategoryWarna,
    Guid PlatformId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record PlatformMonthDayDto(DateOnly Tanggal, long Total, IReadOnlyList<DailyEntryDto> Entries);

public sealed record PlatformMonthCategoryDto(
    Guid? CategoryId, string Name, string Icon, string Warna, long Total, int Count);

public sealed record PlatformMonthDto(
    Guid PlatformId,
    string PlatformName,
    DailyKind Kind,
    YearMonth Bulan,
    long Rencana,
    long Realisasi,
    long DailyTotal,
    long OtherTotal,
    IReadOnlyList<PlatformMonthDayDto> Days,
    IReadOnlyList<PlatformMonthCategoryDto> Categories,
    bool Truncated);

public static class DailyLinkMarker
{
    public static DailyKind? For(Guid platformId, (Guid? Expense, Guid? Income) persisted) =>
        persisted.Expense == platformId ? DailyKind.Expense
        : persisted.Income == platformId ? DailyKind.Income
        : null;
}
