using FluentValidation;
using Planner.Domain.Bills;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Loans;

public sealed record LoanMetricsDto(
    long TotalDibayar,
    long BiayaPinjaman,
    long? PotonganAwal,
    double? BungaEfektifBulanan,
    double? BungaEfektifTahunan,
    YearMonth BulanTerakhir);

public sealed record LoanScheduleRowDto(YearMonth Bulan, long Nominal, long SisaUtangSetelah, BillStatus? BillStatus);

public sealed record LoanDto(
    Guid Id,
    string Nama,
    LoanTipe Tipe,
    LoanStatus Status,
    long? Pokok,
    long Cair,
    YearMonth BulanCair,
    long? Cicilan,
    int? TenorBulan,
    YearMonth? BulanCicilanPertama,
    long? TotalKembali,
    IReadOnlyList<LoanRepayment>? JadwalKembali,
    Guid PlatformCairId,
    Guid PlatformCicilanId,
    string? Catatan,
    LoanMetricsDto Metrics,
    IReadOnlyList<LoanScheduleRowDto> Schedule);

public sealed record LoanTotalsDto(long BiayaUtangAktif);

public sealed record LoanListResponse(IReadOnlyList<LoanDto> Items, LoanTotalsDto Totals);

public interface ILoanBody
{
    string? Nama { get; }

    LoanTipe? Tipe { get; }

    long? Pokok { get; }

    long? Cair { get; }

    YearMonth? BulanCair { get; }

    long? Cicilan { get; }

    int? TenorBulan { get; }

    YearMonth? BulanCicilanPertama { get; }

    long? TotalKembali { get; }

    List<LoanRepayment>? JadwalKembali { get; }

    Guid? PlatformCairId { get; }

    Guid? PlatformCicilanId { get; }

    string? Catatan { get; }

    /// <summary>Due day of the instalment platform: one bill per platform, so loans sharing it share the day.</summary>
    int? TanggalJatuhTempo { get; }
}

public sealed record CreateLoanRequest(
    string? Nama,
    LoanTipe? Tipe,
    long? Pokok,
    long? Cair,
    YearMonth? BulanCair,
    long? Cicilan,
    int? TenorBulan,
    YearMonth? BulanCicilanPertama,
    long? TotalKembali,
    List<LoanRepayment>? JadwalKembali,
    Guid? PlatformCairId,
    Guid? PlatformCicilanId,
    string? Catatan,
    LoanStatus? Status,
    int? TanggalJatuhTempo = null) : ILoanBody;

public sealed record UpdateLoanRequest(
    string? Nama,
    LoanTipe? Tipe,
    long? Pokok,
    long? Cair,
    YearMonth? BulanCair,
    long? Cicilan,
    int? TenorBulan,
    YearMonth? BulanCicilanPertama,
    long? TotalKembali,
    List<LoanRepayment>? JadwalKembali,
    Guid? PlatformCairId,
    Guid? PlatformCicilanId,
    string? Catatan,
    int? TanggalJatuhTempo = null) : ILoanBody;

public sealed record ChangeLoanStatusRequest(LoanStatus? Status);

public abstract class LoanBodyValidator<T> : AbstractValidator<T>
    where T : ILoanBody
{
    private const long Max = 1_000_000_000_000;

    protected LoanBodyValidator()
    {
        RuleFor(x => x.Nama).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Nama pinjaman wajib diisi.")
            .Must(n => n!.Trim().Length <= 80).WithMessage("Nama pinjaman maksimal 80 karakter.");
        RuleFor(x => x.Tipe).NotNull().WithMessage("Tipe pinjaman wajib diisi.");
        RuleFor(x => x.Cair).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Dana cair wajib diisi.")
            .InclusiveBetween(1, Max).WithMessage("Dana cair harus lebih dari 0.");
        RuleFor(x => x.BulanCair).NotNull().WithMessage("Bulan cair wajib diisi.");
        RuleFor(x => x.PlatformCairId).NotNull().WithMessage("Platform cair wajib diisi.");
        RuleFor(x => x.PlatformCicilanId).NotNull().WithMessage("Platform cicilan wajib diisi.");
        RuleFor(x => x.TanggalJatuhTempo).InclusiveBetween(0, 31).When(x => x.TanggalJatuhTempo is not null)
            .WithMessage("Tanggal jatuh tempo harus antara 1 dan 31.");
        RuleFor(x => x.Catatan).MaximumLength(500).WithMessage("Catatan maksimal 500 karakter.");

        When(x => x.Tipe == LoanTipe.Institusi, () =>
        {
            RuleFor(x => x.Pokok).Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("Pokok wajib diisi.")
                .InclusiveBetween(1, Max).WithMessage("Pokok harus lebih dari 0.");
            RuleFor(x => x.Cair)
                .Must((x, cair) => cair is null || x.Pokok is null || cair <= x.Pokok).WithMessage("Dana cair tidak boleh melebihi pokok.");
            RuleFor(x => x.Cicilan).Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("Cicilan wajib diisi.")
                .InclusiveBetween(1, Max).WithMessage("Cicilan harus lebih dari 0.");
            RuleFor(x => x.TenorBulan).Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("Tenor wajib diisi.")
                .InclusiveBetween(1, 120).WithMessage("Tenor harus antara 1 dan 120 bulan.");
            RuleFor(x => x.BulanCicilanPertama).Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("Bulan cicilan pertama wajib diisi.")
                .Must((x, bulan) => x.BulanCair is null || bulan >= x.BulanCair).WithMessage("Cicilan pertama tidak boleh sebelum bulan cair.");
        });

        When(x => x.Tipe == LoanTipe.Pribadi, () =>
        {
            RuleFor(x => x.TotalKembali).Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("Total kembali wajib diisi.")
                .InclusiveBetween(1, Max).WithMessage("Total kembali harus lebih dari 0.")
                .Must((x, total) => x.Cair is null || total >= x.Cair).WithMessage("Total kembali tidak boleh kurang dari dana cair.");
            RuleFor(x => x.JadwalKembali).Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("Jadwal kembali wajib diisi.")
                .Must(j => j!.Count is >= 1 and <= 60).WithMessage("Jadwal kembali harus 1 sampai 60 baris.")
                .Must(j => j!.Select(r => r.Bulan).Distinct().Count() == j!.Count).WithMessage("Bulan pada jadwal kembali harus unik.")
                .Must(j => j!.All(r => r.Bulan.Year > 0 && r.Nominal is >= 1 and <= Max)).WithMessage("Setiap baris jadwal butuh bulan dan nominal lebih dari 0.")
                .Must((x, j) => x.BulanCair is null || j!.All(r => r.Bulan >= x.BulanCair)).WithMessage("Jadwal kembali tidak boleh sebelum bulan cair.")
                .Must((x, j) => x.TotalKembali is null || j!.Sum(r => r.Nominal) == x.TotalKembali).WithMessage("Jumlah jadwal kembali harus sama dengan total kembali.");
        });
    }
}

public sealed class CreateLoanRequestValidator : LoanBodyValidator<CreateLoanRequest>
{
    public CreateLoanRequestValidator() =>
        RuleFor(x => x.Status).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Status wajib diisi.")
            .Must(s => s is LoanStatus.Rencana or LoanStatus.Aktif).WithMessage("Status awal harus rencana atau aktif.");
}

public sealed class UpdateLoanRequestValidator : LoanBodyValidator<UpdateLoanRequest>;

public sealed class ChangeLoanStatusRequestValidator : AbstractValidator<ChangeLoanStatusRequest>
{
    public ChangeLoanStatusRequestValidator() =>
        RuleFor(x => x.Status).NotNull().WithMessage("Status wajib diisi.");
}
