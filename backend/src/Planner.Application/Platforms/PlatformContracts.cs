using FluentValidation;
using Planner.Domain.Common;

namespace Planner.Application.Platforms;

public sealed record PlatformDto(
    Guid Id,
    string Name,
    Jenis Jenis,
    IReadOnlyList<string> Aliases,
    bool IsActive,
    int SortOrder,
    string? Warna,
    string? Catatan,
    bool HasData,
    int RecentUseCount,
    int? TanggalJatuhTempo);

public sealed record PlatformRequest(
    string? Name,
    Jenis? Jenis,
    List<string>? Aliases,
    string? Warna,
    string? Catatan,
    int? SortOrder,
    int? TanggalJatuhTempo = null);

public sealed class PlatformRequestValidator : AbstractValidator<PlatformRequest>
{
    public PlatformRequestValidator()
    {
        RuleFor(x => x.Name).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Nama platform wajib diisi.")
            .Must(n => n!.Trim().Length is >= 1 and <= 60).WithMessage("Nama platform maksimal 60 karakter.");
        RuleFor(x => x.Jenis).NotNull().WithMessage("Jenis wajib diisi.");
        RuleFor(x => x.Aliases).PlatformAliases();
        RuleFor(x => x.Warna).PlatformWarna();
        RuleFor(x => x.TanggalJatuhTempo).InclusiveBetween(0, 31).When(x => x.TanggalJatuhTempo is not null)
            .WithMessage("Tanggal jatuh tempo harus antara 1 dan 31.");
        RuleFor(x => x.Catatan).PlatformCatatan();
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 100_000).When(x => x.SortOrder is not null)
            .WithMessage("Urutan harus antara 0 dan 100.000.");
    }
}

internal static class PlatformRules
{
    public static void PlatformAliases<T>(this IRuleBuilder<T, List<string>?> rule) => rule
        .Must(a => a is null || a.Count <= 20).WithMessage("Alias maksimal 20.")
        .Must(a => a is null || a.All(x => x is not null && x.Trim().Length is >= 1 and <= 60))
        .WithMessage("Setiap alias harus 1 sampai 60 karakter.");

    // Matches and MaximumLength both let null through.
    public static void PlatformWarna<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Matches("^#[0-9A-Fa-f]{6}$").WithMessage("Warna harus berformat #RRGGBB.");

    public static void PlatformCatatan<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(500).WithMessage("Catatan maksimal 500 karakter.");
}
