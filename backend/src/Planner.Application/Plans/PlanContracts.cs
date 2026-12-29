using FluentValidation;
using Planner.Application.Summary;
using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.Domain.Plans;

namespace Planner.Application.Plans;

public sealed record PlanCellDto(long Nominal, long ManualNominal, long LoanNominal, IReadOnlyList<Guid> LoanIds, bool Locked);

public sealed record PlanGridPlatformDto(
    Guid PlatformId,
    string Name,
    bool IsActive,
    long Total,
    IReadOnlyDictionary<YearMonth, PlanCellDto> Cells,
    DailyKind? DailyLink,
    IReadOnlyDictionary<YearMonth, PlanCellStatusDto> Status);

public sealed record PlanCheckRefDto(Guid? AutoId, long? AutoNominal);

public sealed record PlanCellStatusDto(
    long Rencana,
    long Realisasi,
    long Sisa,
    long Lebih,
    RencanaStatus Status,
    bool Checked,
    bool DitandaiLunas,
    bool Checkable,
    PlanCheckRefDto? Check);

public sealed record SavingsPlanCellDto(long Nominal);

public sealed record PlanGridTabunganDto(
    long Total,
    IReadOnlyDictionary<YearMonth, SavingsPlanCellDto> Cells,
    IReadOnlyDictionary<YearMonth, PlanCellStatusDto> Status);

public sealed record CreatePlanCheckRequest(Guid? PlatformId, YearMonth? Bulan);

public sealed class CreatePlanCheckRequestValidator : AbstractValidator<CreatePlanCheckRequest>
{
    public CreatePlanCheckRequestValidator()
    {
        RuleFor(x => x.PlatformId).NotNull().WithMessage("Platform wajib diisi.");
        RuleFor(x => x.Bulan).NotNull().WithMessage("Bulan wajib diisi.");
    }
}

public sealed record PlanGridGroupDto(Jenis Jenis, IReadOnlyList<PlanGridPlatformDto> Platforms);

// Months before bulan_mulai_rencana have no computed values: every figure is null so the grid still gets one row per month.
public sealed record PlanSummaryRowDto(
    YearMonth Bulan,
    long? Masuk,
    long? Keluar,
    long? Sisa,
    long? Saldo,
    long? TabunganAmanKumulatif,
    long? ExpectedTabungan,
    long? TabunganSesuaiTarget,
    long? SisaCicilanKeDepan,
    MonthStatus? Status,
    IReadOnlyDictionary<string, long>? ByJenis,
    SelisihDto? SelisihRealisasiRencana,
    long? RealisasiSisa,
    long? MutasiTabungan,
    long? Tabungan,
    long? TotalAset,
    long? MutasiJoinPlan,
    long? JoinPlan,
    long? Penyesuaian)
{
    public static PlanSummaryRowDto Empty(YearMonth bulan) =>
        new(bulan, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null);

    public static PlanSummaryRowDto From(MonthRowDto row, long? realisasiSisa) => new(
        row.Bulan, row.Masuk, row.Keluar, row.Sisa, row.Saldo, row.TabunganAmanKumulatif, row.ExpectedTabungan,
        row.TabunganSesuaiTarget, row.SisaCicilanKeDepan, row.Status, row.ByJenis, row.SelisihRealisasiRencana,
        realisasiSisa, row.MutasiTabungan, row.Tabungan, row.TotalAset, row.MutasiJoinPlan, row.JoinPlan, row.Penyesuaian);
}

public sealed record PlanGridResponse(
    IReadOnlyList<YearMonth> Months,
    IReadOnlyList<PlanGridGroupDto> Groups,
    PlanGridTabunganDto Tabungan,
    IReadOnlyList<PlanSummaryRowDto> Summary);

public sealed record PutPlanCellRequest
{
    private readonly string? _catatan;

    public Guid? PlatformId { get; init; }

    public YearMonth? Bulan { get; init; }

    public long? Nominal { get; init; }

    // Omitted keeps the stored note; an explicit null or empty string clears it.
    public string? Catatan
    {
        get => _catatan;
        init
        {
            _catatan = value;
            CatatanProvided = true;
        }
    }

    public bool CatatanProvided { get; private init; }
}

public sealed record FillPlanRequest(Guid? PlatformId, YearMonth? From, YearMonth? To, long? Nominal, bool? OnlyEmpty);

public sealed record FillPlanResponse(int Updated, int Skipped);

public sealed record CopyMonthRequest(YearMonth? SourceMonth, YearMonth? TargetMonth, bool? Overwrite);

public sealed record CopyMonthResponse(int Copied, int Skipped);

public sealed class PutPlanCellRequestValidator : AbstractValidator<PutPlanCellRequest>
{
    public PutPlanCellRequestValidator()
    {
        RuleFor(x => x.PlatformId).NotNull().WithMessage("Platform wajib diisi.");
        RuleFor(x => x.Bulan).NotNull().WithMessage("Bulan wajib diisi.");
        RuleFor(x => x.Nominal).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Nominal wajib diisi.")
            .InclusiveBetween(0, PlanRules.MaxNominal).WithMessage("Nominal harus antara 0 dan 1.000.000.000.000.");
        RuleFor(x => x.Catatan).MaximumLength(200).WithMessage("Catatan maksimal 200 karakter.");
    }
}

public sealed class FillPlanRequestValidator : AbstractValidator<FillPlanRequest>
{
    public FillPlanRequestValidator()
    {
        RuleFor(x => x.PlatformId).NotNull().WithMessage("Platform wajib diisi.");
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

public sealed class CopyMonthRequestValidator : AbstractValidator<CopyMonthRequest>
{
    public CopyMonthRequestValidator()
    {
        RuleFor(x => x.SourceMonth).NotNull().WithMessage("Bulan sumber wajib diisi.");
        RuleFor(x => x.TargetMonth).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Bulan tujuan wajib diisi.")
            .Must((x, target) => target != x.SourceMonth).WithMessage("Bulan tujuan harus berbeda dari bulan sumber.");
    }
}

public static class PlanRules
{
    public const long MaxNominal = 1_000_000_000_000;
    public const int MaxMonths = 36;
}
