using FluentValidation;
using Planner.Application.Common;
using Planner.Application.Transactions;
using Planner.Domain.Common;

namespace Planner.Application.BalanceAdjustments;

public sealed record BalanceAdjustmentDto(
    Guid Id,
    DateOnly Tanggal,
    YearMonth BulanAnggaran,
    long SaldoNyata,
    long SaldoTercatat,
    long Selisih,
    string? Catatan,
    DateTimeOffset CreatedAt,
    long TercatatSaatIni,
    bool PerluDitinjau);

public sealed record CreateBalanceAdjustmentRequest(DateOnly? Tanggal, long? SaldoNyata, string? Catatan);

public sealed record BalanceAdjustmentPreviewDto(
    DateOnly Tanggal,
    YearMonth BulanAnggaran,
    long SaldoTercatat,
    long? SaldoNyata,
    long? Selisih,
    DateOnly? TanggalTerakhir);

public static class BalanceAdjustmentRules
{
    public const int MaxCatatan = 200;
    public const int MaxPerUser = 500;
    public const long MaxSaldo = TransactionRules.MaxNominal;
    public static readonly DateOnly MinDate = TransactionRules.MinDate;
    public static readonly DateOnly MaxDate = TransactionRules.MaxDate;
}

public sealed class CreateBalanceAdjustmentRequestValidator : AbstractValidator<CreateBalanceAdjustmentRequest>
{
    public CreateBalanceAdjustmentRequestValidator()
    {
        RuleFor(x => x.Tanggal).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Tanggal wajib diisi.")
            .Must(TransactionRules.InRange).WithMessage("Tanggal di luar rentang yang diizinkan.");
        RuleFor(x => x.SaldoNyata).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Saldo nyata wajib diisi.")
            .InclusiveBetween(-BalanceAdjustmentRules.MaxSaldo, BalanceAdjustmentRules.MaxSaldo)
            .WithMessage("Saldo nyata di luar rentang yang diizinkan.");
        RuleFor(x => x.Catatan).Cascade(CascadeMode.Stop)
            .MaximumLength(BalanceAdjustmentRules.MaxCatatan).WithMessage("Catatan maksimal 200 karakter.")
            .Must(c => !TextSafety.ContainsHidden(c)).WithMessage("Catatan berisi karakter tak terlihat.");
    }
}
