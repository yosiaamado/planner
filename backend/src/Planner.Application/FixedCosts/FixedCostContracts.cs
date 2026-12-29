using FluentValidation;
using Planner.Application.Plans;
using Planner.Application.Platforms;
using Planner.Domain.Common;

namespace Planner.Application.FixedCosts;

/// <param name="Nominal">This month's amount; 0 when the cost has not started, has stopped, or is skipped this month.</param>
/// <param name="Berikutnya">The amount it settles on later when that differs from now; a nominal of 0 means it stops.</param>
public sealed record FixedCostDto(Guid PlatformId, string Name, long Nominal, FixedCostChangeDto? Berikutnya, int? TanggalJatuhTempo);

public sealed record FixedCostChangeDto(YearMonth Bulan, long Nominal);

public sealed record FixedCostsResponse(YearMonth BulanIni, YearMonth BulanTerakhir, IReadOnlyList<FixedCostDto> Items);

public sealed record CreateFixedCostRequest(
    string? Name,
    long? Nominal,
    YearMonth? Mulai,
    int? TanggalJatuhTempo = null,
    List<string>? Aliases = null,
    string? Warna = null,
    string? Catatan = null);

/// <summary>Leaving out nominal and mulai keeps the plan as it is, so a rename never rewrites months.</summary>
public sealed record UpdateFixedCostRequest(string? Name, long? Nominal = null, YearMonth? Mulai = null, int? TanggalJatuhTempo = null);

public sealed class CreateFixedCostRequestValidator : AbstractValidator<CreateFixedCostRequest>
{
    public CreateFixedCostRequestValidator()
    {
        RuleFor(x => x.Name).FixedCostName();
        RuleFor(x => x.Nominal).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Nominal wajib diisi.")
            .InclusiveBetween(1, PlanRules.MaxNominal).WithMessage("Nominal harus antara 1 dan 1.000.000.000.000.");
        RuleFor(x => x.Mulai).NotNull().WithMessage("Bulan mulai wajib diisi.");
        RuleFor(x => x.TanggalJatuhTempo).DueDay();
        RuleFor(x => x.Aliases).PlatformAliases();
        RuleFor(x => x.Warna).PlatformWarna();
        RuleFor(x => x.Catatan).PlatformCatatan();
    }
}

public sealed class UpdateFixedCostRequestValidator : AbstractValidator<UpdateFixedCostRequest>
{
    public UpdateFixedCostRequestValidator()
    {
        RuleFor(x => x.Name).FixedCostName();
        RuleFor(x => x.Nominal)
            .InclusiveBetween(0, PlanRules.MaxNominal).WithMessage("Nominal harus antara 0 dan 1.000.000.000.000.")
            .NotNull().When(x => x.Mulai is not null, ApplyConditionTo.CurrentValidator).WithMessage("Nominal wajib diisi.");
        RuleFor(x => x.Mulai).NotNull().When(x => x.Nominal is not null).WithMessage("Bulan mulai wajib diisi.");
        RuleFor(x => x.TanggalJatuhTempo).DueDay();
    }
}

internal static class FixedCostRules
{
    public static void FixedCostName<T>(this IRuleBuilderInitial<T, string?> rule) => rule.Cascade(CascadeMode.Stop)
        .NotEmpty().WithMessage("Nama wajib diisi.")
        .Must(n => n!.Trim().Length is >= 1 and <= 60).WithMessage("Nama maksimal 60 karakter.");

    public static void DueDay<T>(this IRuleBuilder<T, int?> rule) =>
        rule.InclusiveBetween(0, 31).WithMessage("Tanggal jatuh tempo harus antara 1 dan 31.");
}
