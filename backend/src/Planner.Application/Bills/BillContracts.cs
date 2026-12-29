using FluentValidation;
using Planner.Domain.Bills;
using Planner.Domain.Common;

namespace Planner.Application.Bills;

public sealed record ManualLunasDto(Guid Id, string? Catatan, DateTimeOffset CreatedAt);

public sealed record OverdueBillDto(Guid PlatformId, string PlatformName, YearMonth Bulan, DateOnly JatuhTempo, long Sisa);

public sealed record BillItemDto(
    Guid PlatformId,
    string PlatformName,
    Jenis Jenis,
    YearMonth Bulan,
    long Rencana,
    long Realisasi,
    long Sisa,
    long Lebih,
    BillStatus Status,
    ManualLunasDto? ManualLunas);

public sealed record BillSummaryDto(int TotalBills, int PaidCount, string MonthStatus);

public sealed record BillsResponse(YearMonth Bulan, IReadOnlyList<BillItemDto> Items, BillSummaryDto Summary);

public sealed record MarkPaidRequest(Guid? PlatformId, YearMonth? Bulan, string? Catatan);

public sealed class MarkPaidRequestValidator : AbstractValidator<MarkPaidRequest>
{
    public MarkPaidRequestValidator()
    {
        RuleFor(x => x.PlatformId).NotNull().WithMessage("Platform wajib diisi.");
        RuleFor(x => x.Bulan).NotNull().WithMessage("Bulan wajib diisi.");
        RuleFor(x => x.Catatan).MaximumLength(200).WithMessage("Catatan maksimal 200 karakter.");
    }
}
