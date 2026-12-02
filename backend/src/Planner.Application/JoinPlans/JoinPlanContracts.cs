using System.Text.RegularExpressions;
using FluentValidation;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Application.Plans;
using Planner.Domain.Entities;

namespace Planner.Application.JoinPlans;

public sealed record JoinPlanSummaryDto(
    Guid Id,
    string Nama,
    string? Emoji,
    string? Warna,
    long Target,
    DateOnly? TargetTanggal,
    long Total,
    int Persen,
    bool Tercapai,
    long SaldoSaya,
    JoinPlanPeran PeranSaya,
    int JumlahAnggota);

public sealed record JoinPlanRiwayatDto(
    string Nama, string? Emoji, JoinPlanMemberStatus Status, DateOnly Berakhir, long TotalSetor, long TotalTarik);

public sealed record JoinPlanListDto(
    IReadOnlyList<JoinPlanSummaryDto> Aktif, IReadOnlyList<JoinPlanRiwayatDto> Riwayat, int MaksAnggota);

public sealed record JoinPlanMemberDto(
    Guid Id,
    string Nama,
    JoinPlanPeran Peran,
    JoinPlanMemberStatus Status,
    long Saldo,
    long TotalSetor,
    long TotalTarik,
    DateOnly Bergabung,
    bool Saya);

public sealed record JoinPlanEntryDto(
    Guid Id,
    Guid MemberId,
    string Nama,
    SavingsTipe Tipe,
    long Nominal,
    DateOnly Tanggal,
    string? Keterangan,
    bool Sistem,
    bool MilikSaya,
    bool BisaDihapus,
    DateTimeOffset CreatedAt);

public sealed record JoinPlanDetailDto(
    Guid Id,
    string Nama,
    string? Emoji,
    string? Warna,
    long Target,
    DateOnly? TargetTanggal,
    long Total,
    int Persen,
    bool Tercapai,
    long SaldoSaya,
    JoinPlanPeran PeranSaya,
    Guid MemberIdSaya,
    int JumlahAnggota,
    int MaksAnggota,
    IReadOnlyList<JoinPlanMemberDto> Anggota,
    IReadOnlyList<JoinPlanEntryDto> Riwayat);

public sealed record CreateJoinPlanRequest(
    string? Nama, long? Target, DateOnly? TargetTanggal, string? Emoji, string? Warna, string? NamaTampilan);

public sealed record UpdateJoinPlanRequest(string? Nama, long? Target, DateOnly? TargetTanggal, string? Emoji, string? Warna);

public sealed record CreateJoinPlanEntryRequest(SavingsTipe? Tipe, long? Nominal, string? Keterangan, Guid? IdempotencyKey);

public sealed record JoinByCodeRequest(string? NamaTampilan);

public sealed record LeaveResultDto(long Dikembalikan);

public static class JoinPlanRules
{
    public const int MaxAnggota = 20;
    public const int MaxNama = 60;
    public const int InviteDays = 7;
    public const int MaxKeterangan = 200;
    public const int MaxEmoji = 16;
    public const int MaxNamaTampilan = 100;
    public const string TanggalTargetLampau = "Tanggal target tidak boleh sebelum hari ini.";

    public const string DikembalikanKeluar = "Dikembalikan saat keluar";
    public const string DikembalikanDikeluarkan = "Dikembalikan: dikeluarkan pemilik";
    public const string DikembalikanDihapus = "Dikembalikan: Join Plan dihapus";

    public static bool IsValidEmoji(string? emoji)
    {
        if (string.IsNullOrWhiteSpace(emoji))
        {
            return true;
        }

        if (emoji.Length > MaxEmoji)
        {
            return false;
        }

        foreach (var rune in emoji.EnumerateRunes())
        {
            if (rune.Value == 0xFFFD || System.Text.Rune.IsControl(rune) || System.Text.Rune.IsLetterOrDigit(rune))
            {
                return false;
            }
        }

        return true;
    }
}

internal static class JoinPlanValidation
{
    public static IRuleBuilderOptions<T, string?> Nama<T>(this IRuleBuilderInitial<T, string?> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Nama wajib diisi.")
            .Must(n => n!.Trim().Length <= JoinPlanRules.MaxNama).WithMessage("Nama maksimal 60 karakter.")
            .Must(n => !TextSafety.ContainsHidden(n)).WithMessage("Nama berisi karakter tak terlihat.");

    public static IRuleBuilderOptions<T, long?> Target<T>(this IRuleBuilderInitial<T, long?> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Target harus antara 1 dan 1.000.000.000.000.")
            .InclusiveBetween(1, PlanRules.MaxNominal).WithMessage("Target harus antara 1 dan 1.000.000.000.000.");

    public static IRuleBuilderOptions<T, string?> Emoji<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(JoinPlanRules.IsValidEmoji).WithMessage("Emoji tidak valid.");

    public static IRuleBuilderOptions<T, string?> Warna<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(w => string.IsNullOrWhiteSpace(w) || ColorPattern.IsMatch(w)).WithMessage("Warna harus berformat #RRGGBB.");

    private static readonly Regex ColorPattern = new("^#[0-9A-Fa-f]{6}$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
}

public sealed class CreateJoinPlanRequestValidator : AbstractValidator<CreateJoinPlanRequest>
{
    public CreateJoinPlanRequestValidator(IAppClock clock)
    {
        RuleFor(x => x.Nama).Nama();
        RuleFor(x => x.Target).Target();
        RuleFor(x => x.TargetTanggal)
            .Must(d => d is null || d.Value >= clock.Today).WithMessage(JoinPlanRules.TanggalTargetLampau);
        RuleFor(x => x.Emoji).Emoji();
        RuleFor(x => x.Warna).Warna();
    }
}

public sealed class UpdateJoinPlanRequestValidator : AbstractValidator<UpdateJoinPlanRequest>
{
    public UpdateJoinPlanRequestValidator()
    {
        RuleFor(x => x.Nama).Nama();
        RuleFor(x => x.Target).Target();
        RuleFor(x => x.Emoji).Emoji();
        RuleFor(x => x.Warna).Warna();
    }
}

public sealed class CreateJoinPlanEntryRequestValidator : AbstractValidator<CreateJoinPlanEntryRequest>
{
    public CreateJoinPlanEntryRequestValidator()
    {
        RuleFor(x => x.Tipe).NotNull().WithMessage("Jenis wajib dipilih.");
        RuleFor(x => x.Nominal).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Nominal harus antara 1 dan 1.000.000.000.000.")
            .InclusiveBetween(1, PlanRules.MaxNominal).WithMessage("Nominal harus antara 1 dan 1.000.000.000.000.");
        RuleFor(x => x.Keterangan).Cascade(CascadeMode.Stop)
            .MaximumLength(JoinPlanRules.MaxKeterangan).WithMessage("Keterangan maksimal 200 karakter.")
            .Must(k => !TextSafety.ContainsHidden(k)).WithMessage("Keterangan berisi karakter tak terlihat.");
        RuleFor(x => x.IdempotencyKey)
            .Must(k => k is { } key && key != Guid.Empty).WithMessage("Permintaan tidak valid. Muat ulang halaman.");
    }
}
