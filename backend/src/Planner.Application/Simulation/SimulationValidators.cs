using FluentValidation;
using Planner.Application.Abstractions;
using Planner.Domain.Common;

namespace Planner.Application.Simulation;

public sealed class ScenarioInputDtoValidator : AbstractValidator<ScenarioInputDto>
{
    private const long MaxAmount = 1_000_000_000_000;
    private const int MaxListItems = 200;
    private const int MaxLoans = 3;
    private const int MaxJadwalRows = 60;

    public ScenarioInputDtoValidator(IAppClock clock)
    {
        var current = clock.CurrentMonth;

        RuleFor(x => x.Nama).MaximumLength(80).WithMessage("Nama skenario maksimal 80 karakter.");
        RuleFor(x => x.ExcludeLoanIds).Must(l => l is null || l.Count <= MaxListItems).WithMessage("Terlalu banyak item.");
        RuleFor(x => x.IncludeLoanIds).Must(l => l is null || l.Count <= MaxListItems).WithMessage("Terlalu banyak item.");
        RuleFor(x => x.ExcludePlatformIds).Must(l => l is null || l.Count <= MaxListItems).WithMessage("Terlalu banyak item.");
        RuleFor(x => x.ExcludeLoanIds).Must((x, ids) => !(ids ?? []).Intersect(x.IncludeLoanIds ?? []).Any())
            .WithMessage("Pinjaman tidak boleh ada di excludeLoanIds dan includeLoanIds sekaligus.");

        RuleFor(x => x.Overrides).Must(l => l is null || l.Count <= MaxListItems).WithMessage("Terlalu banyak item.");
        RuleForEach(x => x.Overrides).ChildRules(o =>
        {
            o.RuleFor(v => v.PlatformId).NotNull().WithMessage("Platform wajib diisi.");
            o.RuleFor(v => v.Bulan).Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("Bulan wajib diisi.")
                .Must(b => b!.Value >= current).WithMessage("Bulan tidak boleh sebelum bulan berjalan.");
            o.RuleFor(v => v.Nominal).Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("Nominal wajib diisi.")
                .InclusiveBetween(0, MaxAmount).WithMessage("Nominal harus antara 0 dan 1.000.000.000.000.");
        });
        RuleFor(x => x.Overrides).Must(l => l is null || l.GroupBy(o => (o.PlatformId, o.Bulan)).All(g => g.Count() == 1))
            .WithMessage("Override tidak boleh ganda untuk platform dan bulan yang sama.");

        RuleFor(x => x.Overrides).Must((x, o) => !(o ?? []).Any(v => v.PlatformId is { } id && (x.ExcludePlatformIds ?? []).Contains(id)))
            .WithMessage("Platform tidak boleh ada di excludePlatformIds dan overrides sekaligus.");

        RuleForEach(x => x.ExtraIncome).ChildRules(ExtraLine(current));
        RuleForEach(x => x.ExtraExpense).ChildRules(ExtraLine(current));
        RuleFor(x => x.ExtraIncome).Must(l => l is null || l.Count <= MaxListItems).WithMessage("Terlalu banyak item.");
        RuleFor(x => x.ExtraExpense).Must(l => l is null || l.Count <= MaxListItems).WithMessage("Terlalu banyak item.");

        RuleFor(x => x.Loans).Must(l => l is null || l.Count <= MaxLoans).WithMessage("Maksimal 3 pinjaman per skenario.");
        RuleForEach(x => x.Loans).ChildRules(l =>
        {
            l.RuleFor(v => v.Tipe).NotNull().WithMessage("Tipe pinjaman wajib diisi.");
            l.RuleFor(v => v.Nama).NotEmpty().MaximumLength(80).WithMessage("Nama pinjaman wajib diisi (maks 80 karakter).");
            l.RuleFor(v => v.BulanCair).Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("Bulan cair wajib diisi.")
                .Must(b => b!.Value >= current).WithMessage("Bulan cair tidak boleh sebelum bulan berjalan.");

            l.When(v => v.Tipe == LoanTipe.Institusi, () => InstitusiRules(l));
            l.When(v => v.Tipe == LoanTipe.Pribadi, () => PribadiRules(l));
        });
    }

    private static Action<InlineValidator<ScenarioExtraLineDto>> ExtraLine(YearMonth current) => e =>
    {
        e.RuleFor(v => v.Label).NotEmpty().MaximumLength(80).WithMessage("Label wajib diisi (maks 80 karakter).");
        e.RuleFor(v => v.Bulan).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Bulan wajib diisi.")
            .Must(b => b!.Value >= current).WithMessage("Bulan tidak boleh sebelum bulan berjalan.");
        e.RuleFor(v => v.Nominal).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Nominal wajib diisi.")
            .InclusiveBetween(0, MaxAmount).WithMessage("Nominal harus antara 0 dan 1.000.000.000.000.");
    };

    private static void InstitusiRules(InlineValidator<ScenarioLoanDto> l)
    {
        l.RuleFor(v => v.Pokok).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Pokok wajib diisi.")
            .InclusiveBetween(1, MaxAmount).WithMessage("Pokok harus lebih dari 0.");
        l.RuleFor(v => v.TenorBulan).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Tenor wajib diisi.")
            .InclusiveBetween(1, 120).WithMessage("Tenor harus antara 1 dan 120 bulan.");
        l.RuleFor(v => v.BulanCicilanPertama).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Bulan cicilan pertama wajib diisi.")
            .Must((v, b) => v.BulanCair is null || b!.Value >= v.BulanCair.Value)
            .WithMessage("Bulan cicilan pertama tidak boleh sebelum bulan cair.");

        l.When(v => v.Scale is null, () =>
        {
            l.RuleFor(v => v.Cair).Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("Cair wajib diisi (atau pakai scale).")
                .InclusiveBetween(1, MaxAmount).WithMessage("Cair harus lebih dari 0.")
                .Must((v, c) => v.Pokok is null || c!.Value <= v.Pokok.Value).WithMessage("Cair tidak boleh melebihi pokok.");
            l.RuleFor(v => v.Cicilan).Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("Cicilan wajib diisi (atau pakai scale).")
                .InclusiveBetween(1, MaxAmount).WithMessage("Cicilan harus lebih dari 0.");
        });
        l.When(v => v.Scale is not null, () =>
        {
            l.RuleFor(v => v.Cair).Null().WithMessage("Jangan kirim cair bersama scale.");
            l.RuleFor(v => v.Cicilan).Null().WithMessage("Jangan kirim cicilan bersama scale.");
            l.RuleFor(v => v.Scale!.RefPokok).Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("refPokok wajib diisi.")
                .InclusiveBetween(1, MaxAmount).WithMessage("refPokok harus lebih dari 0.");
            l.RuleFor(v => v.Scale!.RefCair).Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("refCair wajib diisi.")
                .InclusiveBetween(1, MaxAmount).WithMessage("refCair harus lebih dari 0.");
            l.RuleFor(v => v.Scale!.RefCicilan).Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("refCicilan wajib diisi.")
                .InclusiveBetween(1, MaxAmount).WithMessage("refCicilan harus lebih dari 0.");
        });
    }

    private static void PribadiRules(InlineValidator<ScenarioLoanDto> l)
    {
        l.RuleFor(v => v.Cair).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Cair wajib diisi.")
            .InclusiveBetween(1, MaxAmount).WithMessage("Cair harus lebih dari 0.");
        l.RuleFor(v => v.TotalKembali).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Total kembali wajib diisi.")
            .InclusiveBetween(1, MaxAmount).WithMessage("Total kembali harus lebih dari 0.")
            .Must((v, t) => v.Cair is null || t!.Value >= v.Cair.Value).WithMessage("Total kembali tidak boleh kurang dari cair.");
        l.RuleFor(v => v.JadwalKembali).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Jadwal kembali wajib diisi.")
            .Must(j => j!.Count is >= 1 and <= MaxJadwalRows).WithMessage("Jadwal kembali harus 1 sampai 60 baris.")
            .Must(j => j!.All(r => r.Bulan is not null && r.Nominal is > 0 and <= MaxAmount))
            .WithMessage("Setiap baris jadwal wajib punya bulan dan nominal lebih dari 0.")
            .Must(j => j!.Select(r => r.Bulan).Distinct().Count() == j!.Count).WithMessage("Bulan pada jadwal tidak boleh ganda.")
            .Must((v, j) => v.BulanCair is null || j!.All(r => r.Bulan is null || r.Bulan.Value >= v.BulanCair.Value))
            .WithMessage("Bulan jadwal tidak boleh sebelum bulan cair.")
            .Must((v, j) => v.TotalKembali is null || j!.Sum(r => r.Nominal ?? 0) == v.TotalKembali.Value)
            .WithMessage("Jumlah jadwal harus sama dengan total kembali.");
    }
}

public sealed class RunSimulationRequestValidator : AbstractValidator<RunSimulationRequest>
{
    public RunSimulationRequestValidator(IAppClock clock)
    {
        RuleFor(x => x.Scenarios).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Skenario wajib diisi.")
            .Must(s => s!.Count is >= 1 and <= 4).WithMessage("Jumlah skenario harus 1 sampai 4.");
        RuleForEach(x => x.Scenarios).NotNull().SetValidator(new ScenarioInputDtoValidator(clock));
    }
}

public sealed class MinimalPrincipalRequestValidator : AbstractValidator<MinimalPrincipalRequest>
{
    private const long MaxPokok = 1_000_000_000_000;
    private const long MaxStep = 1_000_000_000;
    private const long MaxCandidates = 10_000;

    public MinimalPrincipalRequestValidator(IAppClock clock)
    {
        RuleFor(x => x.Scenario).NotNull().WithMessage("Skenario wajib diisi.");
        RuleFor(x => x.Scenario!).SetValidator(new ScenarioInputDtoValidator(clock)).When(x => x.Scenario is not null);
        RuleFor(x => x.LoanIndex).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("loanIndex wajib diisi.")
            .Must((r, i) => r.Scenario?.Loans is { } loans && i!.Value >= 0 && i.Value < loans.Count)
            .WithMessage("loanIndex di luar daftar pinjaman skenario.")
            .Must((r, i) => r.Scenario!.Loans![i!.Value].Scale is not null)
            .WithMessage("Pinjaman pada loanIndex harus memakai scale.");
        RuleFor(x => x.Step).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("step wajib diisi.")
            .InclusiveBetween(1, MaxStep).WithMessage("step harus antara 1 dan 1.000.000.000.");
        RuleFor(x => x.MaxPokok).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("maxPokok wajib diisi.")
            .InclusiveBetween(1, MaxPokok).WithMessage("maxPokok harus antara 1 dan 1.000.000.000.000.")
            .Must((r, m) => r.Step is not { } step || step < 1 || (m!.Value / step) + 1 <= MaxCandidates)
            .WithMessage("Terlalu banyak kandidat pokok (maksimal 10.000); perbesar step atau kecilkan maxPokok.");
    }
}

public sealed class BreakEvenRequestValidator : AbstractValidator<BreakEvenRequest>
{
    private const long MaxAmount = 1_000_000_000_000;

    public BreakEvenRequestValidator()
    {
        RuleFor(x => x.A).NotNull().WithMessage("Penawaran A wajib diisi.");
        RuleFor(x => x.B).NotNull().WithMessage("Penawaran B wajib diisi.");
        RuleFor(x => x.A!.Cair).Cascade(CascadeMode.Stop).NotNull().InclusiveBetween(1, MaxAmount)
            .WithMessage("Cair harus lebih dari 0.").When(x => x.A is not null);
        RuleFor(x => x.A!.Cicilan).Cascade(CascadeMode.Stop).NotNull().InclusiveBetween(1, MaxAmount)
            .WithMessage("Cicilan harus lebih dari 0.").When(x => x.A is not null);
        RuleFor(x => x.B!.Cair).Cascade(CascadeMode.Stop).NotNull().InclusiveBetween(1, MaxAmount)
            .WithMessage("Cair harus lebih dari 0.").When(x => x.B is not null);
        RuleFor(x => x.B!.Cicilan).Cascade(CascadeMode.Stop).NotNull().InclusiveBetween(1, MaxAmount)
            .WithMessage("Cicilan harus lebih dari 0.").When(x => x.B is not null);
        RuleFor(x => x.TenorBulan).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Tenor wajib diisi.")
            .InclusiveBetween(1, 120).WithMessage("Tenor harus antara 1 dan 120 bulan.");
    }
}

public sealed class ApplySimulationRequestValidator : AbstractValidator<ApplySimulationRequest>
{
    public ApplySimulationRequestValidator(IAppClock clock)
    {
        RuleFor(x => x.Scenario).NotNull().WithMessage("Skenario wajib diisi.");
        RuleFor(x => x.Scenario!).SetValidator(new ScenarioInputDtoValidator(clock)).When(x => x.Scenario is not null);
        RuleFor(x => x.LoanIndexes).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("loanIndexes wajib diisi.")
            .Must(i => i!.Count is >= 1 and <= 3).WithMessage("loanIndexes harus berisi 1 sampai 3 indeks.")
            .Must(i => i!.Distinct().Count() == i!.Count).WithMessage("loanIndexes tidak boleh ganda.")
            .Must((r, i) => r.Scenario?.Loans is null || i!.All(x => x >= 0 && x < r.Scenario.Loans.Count))
            .WithMessage("loanIndexes berisi indeks di luar daftar pinjaman skenario.");
    }
}
