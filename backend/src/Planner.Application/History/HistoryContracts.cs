using Planner.Domain.Common;

namespace Planner.Application.History;

public sealed record HistoryItemDto(Guid PlatformId, string PlatformName, long Nominal);

public sealed record HistoryMonthDto(
    YearMonth Bulan,
    string Status,
    long? PendapatanBersih,
    string? PendapatanRumus,
    long? Needs,
    long TotalCicilan,
    IReadOnlyList<HistoryItemDto> Items);

public sealed record HistoryResponse(IReadOnlyList<HistoryMonthDto> Months);
