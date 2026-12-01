using FluentValidation;
using Planner.Application.Bills;
using Planner.Domain.Common;

namespace Planner.Application.Transactions;

public sealed record TransactionDto(
    Guid Id,
    DateOnly Tanggal,
    YearMonth BulanAnggaran,
    Guid PlatformId,
    string PlatformName,
    Jenis Jenis,
    long Nominal,
    string? Keterangan,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    Guid? DailyCategoryId,
    string? DailyCategoryName,
    DailyKind? DailyKind);

public sealed record TransactionResult(TransactionDto Transaction, BillItemDto? Bill);

public sealed record CreateTransactionRequest(
    DateOnly? Tanggal, Guid? PlatformId, long? Nominal, string? Keterangan, YearMonth? BulanAnggaran);

public sealed record UpdateTransactionRequest(
    DateOnly? Tanggal, Guid? PlatformId, long? Nominal, string? Keterangan, YearMonth? BulanAnggaran);

public sealed record TransactionFilter(YearMonth? Bulan, Guid? PlatformId, string? Jenis, string? Q, int? Page, int? PageSize);

internal static class TransactionRules
{
    public const long MaxNominal = 1_000_000_000_000;
    public static readonly DateOnly MinDate = new(2000, 1, 1);
    public static readonly DateOnly MaxDate = new(2100, 12, 31);

    public static bool InRange(DateOnly? date) => date is { } d && d >= MinDate && d <= MaxDate;
}

public sealed class CreateTransactionRequestValidator : AbstractValidator<CreateTransactionRequest>
{
    public CreateTransactionRequestValidator()
    {
        RuleFor(x => x.Tanggal).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Tanggal wajib diisi.")
            .Must(TransactionRules.InRange).WithMessage("Tanggal di luar rentang yang diizinkan.");
        RuleFor(x => x.PlatformId).NotNull().WithMessage("Platform wajib diisi.");
        RuleFor(x => x.Nominal).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Nominal wajib diisi.")
            .InclusiveBetween(1, TransactionRules.MaxNominal).WithMessage("Nominal harus lebih dari 0.");
        RuleFor(x => x.Keterangan).MaximumLength(200).WithMessage("Keterangan maksimal 200 karakter.");
    }
}

public sealed class UpdateTransactionRequestValidator : AbstractValidator<UpdateTransactionRequest>
{
    public UpdateTransactionRequestValidator()
    {
        RuleFor(x => x.Tanggal).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Tanggal wajib diisi.")
            .Must(TransactionRules.InRange).WithMessage("Tanggal di luar rentang yang diizinkan.");
        RuleFor(x => x.PlatformId).NotNull().WithMessage("Platform wajib diisi.");
        RuleFor(x => x.Nominal).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Nominal wajib diisi.")
            .InclusiveBetween(1, TransactionRules.MaxNominal).WithMessage("Nominal harus lebih dari 0.");
        RuleFor(x => x.Keterangan).MaximumLength(200).WithMessage("Keterangan maksimal 200 karakter.");
        RuleFor(x => x.BulanAnggaran).NotNull().WithMessage("Bulan anggaran wajib diisi.");
    }
}
