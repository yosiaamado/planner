using FluentValidation;
using Planner.Application.Common;
using Planner.Application.Plans;
using Planner.Application.Transactions;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Savings;

public sealed record SavingsEntryDto(
    Guid Id,
    DateOnly Tanggal,
    YearMonth BulanAnggaran,
    SavingsTipe Tipe,
    long Nominal,
    string? Keterangan,
    long SaldoSetelah,
    bool DariRencana,
    DateTimeOffset CreatedAt);

public sealed record SavingsLedgerDto(long SaldoAwal, long Saldo, IReadOnlyList<SavingsEntryDto> Entries);

public sealed record CreateSavingsEntryRequest(
    DateOnly? Tanggal, SavingsTipe? Tipe, long? Nominal, string? Keterangan, YearMonth? BulanAnggaran);

public sealed record PutSavingsPlanRequest(YearMonth? Bulan, long? Nominal);

public sealed record SavingsPlanDto(YearMonth Bulan, long Nominal);

public sealed record FillSavingsPlanRequest(YearMonth? From, YearMonth? To, long? Nominal, bool? OnlyEmpty);

public sealed record SavingsPlanCheckRequest(YearMonth? Bulan);

public static class SavingsRules
{
    public const int MaxKeterangan = 200;
    public const string SetoranRencana = "Setoran rencana";
}

public sealed class CreateSavingsEntryRequestValidator : AbstractValidator<CreateSavingsEntryRequest>
{
    public CreateSavingsEntryRequestValidator()
    {
        RuleFor(x => x.Tanggal).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Tanggal wajib diisi.")
            .Must(TransactionRules.InRange).WithMessage("Tanggal di luar rentang yang diizinkan.");
        RuleFor(x => x.Tipe).NotNull().WithMessage("Jenis wajib dipilih.");
        RuleFor(x => x.Nominal).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Nominal wajib diisi.")
            .InclusiveBetween(1, PlanRules.MaxNominal).WithMessage("Nominal harus antara 1 dan 1.000.000.000.000.");
        RuleFor(x => x.Keterangan).Cascade(CascadeMode.Stop)
            .MaximumLength(SavingsRules.MaxKeterangan).WithMessage("Keterangan maksimal 200 karakter.")
            .Must(k => !TextSafety.ContainsHidden(k)).WithMessage("Keterangan berisi karakter tak terlihat.");
    }
}

public sealed class PutSavingsPlanRequestValidator : AbstractValidator<PutSavingsPlanRequest>
{
    public PutSavingsPlanRequestValidator()
    {
        RuleFor(x => x.Bulan).NotNull().WithMessage("Bulan wajib diisi.");
        RuleFor(x => x.Nominal).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Nominal wajib diisi.")
            .InclusiveBetween(0, PlanRules.MaxNominal).WithMessage("Nominal harus antara 0 dan 1.000.000.000.000.");
    }
}

public sealed class FillSavingsPlanRequestValidator : AbstractValidator<FillSavingsPlanRequest>
{
    public FillSavingsPlanRequestValidator()
    {
        RuleFor(x => x.From).NotNull().WithMessage("Bulan awal wajib diisi.");
        RuleFor(x => x.To).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Bulan akhir wajib diisi.")
            .Must((x, to) => x.From is null || to >= x.From).WithMessage("Bulan akhir tidak boleh sebelum bulan awal.")
            .Must((x, to) => x.From is null || x.From.Value.MonthsUntil(to!.Value) < PlanRules.MaxMonths)
            .WithMessage("Rentang maksimal 36 bulan.");
        RuleFor(x => x.Nominal).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Nominal wajib diisi.")
            .InclusiveBetween(0, PlanRules.MaxNominal).WithMessage("Nominal harus antara 0 dan 1.000.000.000.000.");
    }
}

public sealed class SavingsPlanCheckRequestValidator : AbstractValidator<SavingsPlanCheckRequest>
{
    public SavingsPlanCheckRequestValidator() =>
        RuleFor(x => x.Bulan).NotNull().WithMessage("Bulan wajib diisi.");
}
