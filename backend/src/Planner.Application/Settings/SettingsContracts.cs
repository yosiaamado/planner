using FluentValidation;
using Planner.Domain.Common;

namespace Planner.Application.Settings;

public sealed record SettingsDto(
    long SaldoAwal,
    DateOnly TanggalSaldoAwal,
    YearMonth BulanMulaiRencana,
    long GajiDefault,
    int TanggalBatasGaji,
    long TargetTabunganPerBulan,
    long BufferMinimum,
    string Timezone,
    string MataUang,
    long SaldoAwalTabungan);

public sealed record UpdateSettingsRequest(
    long? SaldoAwal,
    DateOnly? TanggalSaldoAwal,
    YearMonth? BulanMulaiRencana,
    long? GajiDefault,
    int? TanggalBatasGaji,
    long? TargetTabunganPerBulan,
    long? BufferMinimum,
    long? SaldoAwalTabungan = null);

public sealed class UpdateSettingsRequestValidator : AbstractValidator<UpdateSettingsRequest>
{
    private const long MaxAmount = 1_000_000_000_000;

    public UpdateSettingsRequestValidator()
    {
        RuleFor(x => x.SaldoAwal).NotNull().WithMessage("Saldo awal wajib diisi.");
        RuleFor(x => x.SaldoAwalTabungan).InclusiveBetween(0, MaxAmount)
            .When(x => x.SaldoAwalTabungan is not null)
            .WithMessage("Saldo awal tabungan harus antara 0 dan 1.000.000.000.000.");
        RuleFor(x => x.TanggalSaldoAwal).NotNull().WithMessage("Tanggal saldo awal wajib diisi.");
        RuleFor(x => x.BulanMulaiRencana).NotNull().WithMessage("Bulan mulai rencana wajib diisi.");
        RuleFor(x => x.GajiDefault).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Gaji default wajib diisi.")
            .InclusiveBetween(0, MaxAmount).WithMessage("Gaji default harus antara 0 dan 1.000.000.000.000.");
        RuleFor(x => x.TanggalBatasGaji).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Tanggal batas gaji wajib diisi.")
            .InclusiveBetween(1, 28).WithMessage("Tanggal batas gaji harus antara 1 dan 28.");
        RuleFor(x => x.TargetTabunganPerBulan).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Target tabungan wajib diisi.")
            .InclusiveBetween(0, MaxAmount).WithMessage("Target tabungan harus antara 0 dan 1.000.000.000.000.");
        RuleFor(x => x.BufferMinimum).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Buffer minimum wajib diisi.")
            .InclusiveBetween(0, MaxAmount).WithMessage("Buffer minimum harus antara 0 dan 1.000.000.000.000.");
    }
}
