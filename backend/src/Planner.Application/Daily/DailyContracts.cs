using System.Text.RegularExpressions;
using FluentValidation;
using Planner.Application.Common;
using Planner.Domain.Common;

namespace Planner.Application.Daily;

public enum CategoryBudgetStatus
{
    Aman,
    Hampir,
    Over,
    TanpaBudget,
}

public sealed record DailyCategoryDto(
    Guid Id, DailyKind Kind, string Name, string Icon, string Warna, int SortOrder, bool IsArchived, int EntryCount);

public sealed record DailyEntryDto(
    Guid Id,
    DailyKind Kind,
    DateOnly Tanggal,
    YearMonth Bulan,
    long Nominal,
    string? Catatan,
    Guid CategoryId,
    string CategoryName,
    string CategoryIcon,
    string CategoryWarna,
    Guid PlatformId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record DailyLinkRefDto(Guid PlatformId, string Name, Jenis Jenis, bool Persisted);

public sealed record DailyLinksDto(DailyLinkRefDto? Expense, DailyLinkRefDto? Income);

public sealed record MovedEntriesDto(int Expense, int Income);

public sealed record PutDailyLinksResponse(DailyLinksDto Links, MovedEntriesDto MovedEntries);

public sealed record DailyBudgetItemDto(Guid CategoryId, long Nominal);

public sealed record DailyBudgetsDto(YearMonth Bulan, IReadOnlyList<DailyBudgetItemDto> Items);

public sealed record CopyBudgetsResult(int Copied, int Skipped);

public sealed record DailyDayDto(DateOnly Tanggal, long Expense, long Income, IReadOnlyList<DailyEntryDto> Entries);

public sealed record DailyEntriesDto(YearMonth Bulan, IReadOnlyList<DailyDayDto> Days, bool Truncated);

public sealed record DailyPerDayDto(DateOnly Tanggal, long Expense, long Income);

public sealed record DailyPerCategoryDto(
    Guid? CategoryId, string Name, string Icon, string Warna, long Spent, long? Budget, long? Sisa, CategoryBudgetStatus Status);

public sealed record DailyIncomeDto(long Rencana, long Realisasi);

public sealed record DailyOverviewDto(
    YearMonth Bulan,
    DateOnly Today,
    int DaysInMonth,
    int RemainingDays,
    DailyLinksDto Links,
    long Budget,
    long Spent,
    long SpentToday,
    long SisaBulanIni,
    long? SisaPerHari,
    long? JatahHariIni,
    long? SisaHariIni,
    bool OverBudget,
    DailyIncomeDto Income,
    IReadOnlyList<DailyPerDayDto> PerDay,
    IReadOnlyList<DailyPerCategoryDto> PerCategory,
    long CategoryBudgetTotal);

public sealed record CreateDailyCategoryRequest(string? Kind, string? Name, string? Icon, string? Warna);

public sealed record UpdateDailyCategoryRequest(string? Name, string? Icon, string? Warna);

public sealed record ReorderDailyCategoriesRequest(string? Kind, List<Guid>? Ids);

public sealed record DailyBudgetItemRequest(Guid? CategoryId, long? Nominal);

public sealed record PutDailyBudgetsRequest(YearMonth? Bulan, List<DailyBudgetItemRequest>? Items);

public sealed record CopyDailyBudgetsRequest(YearMonth? SourceMonth, YearMonth? TargetMonth, bool Overwrite);

public sealed record DailyEntryRequest(DateOnly? Tanggal, long? Nominal, Guid? CategoryId, string? Catatan);

public sealed record PutDailyLinksRequest(Guid? ExpensePlatformId, Guid? IncomePlatformId);

public static partial class DailyRules
{
    public const long MaxNominal = 1_000_000_000_000;
    public const int MaxCategoriesPerKind = 50;
    public const int MaxEntriesPerList = 2000;

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    public static partial Regex WarnaPattern();

    public static IRuleBuilderOptions<T, string?> CategoryName<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Nama wajib diisi.")
            .Must(n => n is null || n.Trim().Length <= 40).WithMessage("Nama maksimal 40 karakter.")
            .Must(n => !TextSafety.ContainsHidden(n)).WithMessage("Nama berisi karakter tak terlihat.");

    public static IRuleBuilderOptions<T, string?> CategoryIcon<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(i => i is not null && DailyIcons.All.Contains(i)).WithMessage("Ikon tidak dikenal.");

    public static IRuleBuilderOptions<T, string?> CategoryWarna<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(w => w is not null && WarnaPattern().IsMatch(w)).WithMessage("Warna harus berformat #RRGGBB.");
}

public sealed class CreateDailyCategoryRequestValidator : AbstractValidator<CreateDailyCategoryRequest>
{
    public CreateDailyCategoryRequestValidator()
    {
        RuleFor(x => x.Kind).Must(k => k is "expense" or "income").WithMessage("Jenis kategori harus expense atau income.");
        RuleFor(x => x.Name).CategoryName();
        RuleFor(x => x.Icon).CategoryIcon();
        RuleFor(x => x.Warna).CategoryWarna();
    }
}

public sealed class UpdateDailyCategoryRequestValidator : AbstractValidator<UpdateDailyCategoryRequest>
{
    public UpdateDailyCategoryRequestValidator()
    {
        RuleFor(x => x.Name).CategoryName();
        RuleFor(x => x.Icon).CategoryIcon();
        RuleFor(x => x.Warna).CategoryWarna();
    }
}

public sealed class ReorderDailyCategoriesRequestValidator : AbstractValidator<ReorderDailyCategoriesRequest>
{
    public ReorderDailyCategoriesRequestValidator()
    {
        RuleFor(x => x.Kind).Must(k => k is "expense" or "income").WithMessage("Jenis kategori harus expense atau income.");
        RuleFor(x => x.Ids).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Daftar id wajib diisi.")
            .Must(ids => ids!.Count is >= 1 and <= 100).WithMessage("Daftar id harus 1 sampai 100.")
            .Must(ids => ids!.Distinct().Count() == ids!.Count).WithMessage("Daftar id tidak boleh duplikat.");
    }
}

public sealed class PutDailyBudgetsRequestValidator : AbstractValidator<PutDailyBudgetsRequest>
{
    public PutDailyBudgetsRequestValidator()
    {
        RuleFor(x => x.Bulan).NotNull().WithMessage("Bulan wajib diisi.");
        RuleFor(x => x.Items).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Daftar budget wajib diisi.")
            .Must(items => items!.Count is >= 1 and <= 100).WithMessage("Daftar budget harus 1 sampai 100.")
            .Must(items => items!.Select(i => i.CategoryId).Distinct().Count() == items!.Count).WithMessage("Kategori tidak boleh duplikat.");
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.CategoryId).NotNull().WithMessage("Kategori wajib diisi.");
            item.RuleFor(i => i.Nominal).Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("Nominal wajib diisi.")
                .InclusiveBetween(0, DailyRules.MaxNominal).WithMessage("Nominal harus antara 0 dan 1.000.000.000.000.");
        });
    }
}

public sealed class CopyDailyBudgetsRequestValidator : AbstractValidator<CopyDailyBudgetsRequest>
{
    public CopyDailyBudgetsRequestValidator()
    {
        RuleFor(x => x.SourceMonth).NotNull().WithMessage("Bulan sumber wajib diisi.");
        RuleFor(x => x.TargetMonth).NotNull().WithMessage("Bulan tujuan wajib diisi.")
            .Must((x, target) => target != x.SourceMonth).WithMessage("Bulan tujuan harus berbeda dari bulan sumber.");
    }
}

public sealed class DailyEntryRequestValidator : AbstractValidator<DailyEntryRequest>
{
    public DailyEntryRequestValidator()
    {
        RuleFor(x => x.Tanggal).NotNull().WithMessage("Tanggal wajib diisi.");
        RuleFor(x => x.Nominal).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Nominal wajib diisi.")
            .InclusiveBetween(1, DailyRules.MaxNominal).WithMessage("Nominal harus lebih dari 0.");
        RuleFor(x => x.CategoryId).NotNull().WithMessage("Kategori wajib diisi.");
        RuleFor(x => x.Catatan).MaximumLength(200).WithMessage("Catatan maksimal 200 karakter.")
            .Must(c => !TextSafety.ContainsHidden(c)).WithMessage("Catatan berisi karakter tak terlihat.");
    }
}

public sealed class PutDailyLinksRequestValidator : AbstractValidator<PutDailyLinksRequest>
{
    public PutDailyLinksRequestValidator()
    {
        RuleFor(x => x.ExpensePlatformId).NotNull().WithMessage("Platform pengeluaran wajib diisi.");
        RuleFor(x => x.IncomePlatformId).NotNull().WithMessage("Platform pemasukan wajib diisi.");
    }
}
