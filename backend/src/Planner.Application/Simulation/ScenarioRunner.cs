using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Calculation;
using Planner.Application.Common;
using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Domain.Loans;
using Planner.Domain.Simulation;

namespace Planner.Application.Simulation;

public sealed record ScenarioContext(
    CashflowInput Baseline,
    long GajiDefault,
    IReadOnlyDictionary<Guid, LoanSpec> LoansById,
    IReadOnlyDictionary<Guid, IReadOnlyList<MonthAmount>> LoanItems,
    IReadOnlyDictionary<Guid, Loan> LoanEntities);

public sealed class ScenarioRunner(CashflowInputLoader loader, IAppDbContext db) : IApplicationService
{
    public async Task<ScenarioContext> PrepareAsync(IReadOnlyList<ScenarioInputDto> scenarios, Func<int, string> fieldPrefix, CancellationToken ct)
    {
        var (baseline, platforms) = await loader.LoadAsync(CashflowMode.Proyeksi, null, ct);
        var settings = await db.Settings.AsNoTracking().FirstOrDefaultAsync(ct);

        var loanIds = scenarios
            .SelectMany(s => (s.ExcludeLoanIds ?? []).Concat(s.IncludeLoanIds ?? []))
            .Distinct()
            .ToList();
        var loans = loanIds.Count == 0
            ? []
            : await db.Loans.AsNoTracking().Where(l => loanIds.Contains(l.Id)).ToListAsync(ct);
        var loanById = loans.ToDictionary(l => l.Id);

        var knownPlatforms = platforms.Select(p => p.Id).ToHashSet();
        for (var i = 0; i < scenarios.Count; i++)
        {
            CheckMonths(scenarios[i], fieldPrefix(i), baseline.StartMonth, baseline.CurrentMonth);
            Check(scenarios[i], fieldPrefix(i), loanById, knownPlatforms);
        }

        var excludedIds = scenarios.SelectMany(s => s.ExcludeLoanIds ?? []).Distinct().ToList();
        var storedItems = excludedIds.Count == 0
            ? []
            : await db.PlanItems.AsNoTracking().Where(p => p.LoanId != null && excludedIds.Contains(p.LoanId.Value)).ToListAsync(ct);

        var specs = new Dictionary<Guid, LoanSpec>();
        var items = new Dictionary<Guid, IReadOnlyList<MonthAmount>>();
        foreach (var loan in loans)
        {
            var spec = ToSpec(loan);
            specs[loan.Id] = spec;
            items[loan.Id] = excludedIds.Contains(loan.Id)
                ? storedItems.Where(p => p.LoanId == loan.Id).Select(p => new MonthAmount(p.PlatformId, p.Bulan, p.Nominal)).ToList()
                : LoanPlanGenerator.Generate(spec);
        }

        return new ScenarioContext(baseline, settings?.GajiDefault ?? 0, specs, items, loanById);
    }

    public static ScenarioResultDto Run(ScenarioContext context, ScenarioInputDto input) =>
        ToDto(Guarded(() => ScenarioCalculator.Run(context.Baseline, context.LoansById, context.LoanItems, ToDomain(input), context.GajiDefault)));

    public static MinimalPrincipalResponse FindMinimalPrincipal(ScenarioContext context, ScenarioInputDto input, int loanIndex, long step, long maxPokok, long? buffer = null)
    {
        var baseline = buffer is { } b ? context.Baseline with { BufferMinimum = b } : context.Baseline;
        var result = Guarded(() => MinimalPrincipalSearch.Find(
            baseline, context.LoansById, context.LoanItems, ToDomain(input), context.GajiDefault, loanIndex, step, maxPokok));
        return new MinimalPrincipalResponse(
            result.Found,
            result.Pokok,
            result.Cair,
            result.Cicilan,
            result.SaldoTerendah is { } s ? new MonthSaldoDto(s.Bulan, s.Saldo) : null,
            result.Checked);
    }

    public static ScenarioInput ToDomain(ScenarioInputDto d) => new(
        d.Nama,
        d.ExcludeLoanIds ?? [],
        d.IncludeLoanIds ?? [],
        d.ExcludePlatformIds ?? [],
        (d.Overrides ?? []).Select(o => new ScenarioOverride(o.PlatformId!.Value, o.Bulan!.Value, o.Nominal!.Value)).ToList(),
        (d.ExtraIncome ?? []).Select(e => new ScenarioExtraLine(e.Label!, e.Bulan!.Value, e.Nominal!.Value)).ToList(),
        (d.ExtraExpense ?? []).Select(e => new ScenarioExtraLine(e.Label!, e.Bulan!.Value, e.Nominal!.Value)).ToList(),
        (d.Loans ?? []).Select(ToLoan).ToList());

    private static ScenarioLoan ToLoan(ScenarioLoanDto l) => new(
        l.Tipe!.Value,
        l.Nama!,
        l.BulanCair!.Value,
        l.Pokok,
        l.Cair,
        l.Cicilan,
        l.Scale is null ? null : new ScenarioScale(l.Scale.RefPokok!.Value, l.Scale.RefCair!.Value, l.Scale.RefCicilan!.Value),
        l.TenorBulan,
        l.BulanCicilanPertama,
        l.TotalKembali,
        l.JadwalKembali?.Select(r => (r.Bulan!.Value, r.Nominal!.Value)).ToList(),
        l.PlatformCairId,
        l.PlatformCicilanId);

    private static void CheckMonths(ScenarioInputDto input, string prefix, YearMonth start, YearMonth current)
    {
        var check = new MonthBoundsCheck(start);
        var overrides = input.Overrides ?? [];
        for (var i = 0; i < overrides.Count; i++)
        {
            check.Month($"{prefix}overrides[{i}].bulan", overrides[i].Bulan)
                .NotBefore($"{prefix}overrides[{i}].bulan", overrides[i].Bulan, current, "Bulan tidak boleh sebelum bulan berjalan.");
        }

        var income = input.ExtraIncome ?? [];
        for (var i = 0; i < income.Count; i++)
        {
            check.Month($"{prefix}extraIncome[{i}].bulan", income[i].Bulan)
                .NotBefore($"{prefix}extraIncome[{i}].bulan", income[i].Bulan, current, "Bulan tidak boleh sebelum bulan berjalan.");
        }

        var expense = input.ExtraExpense ?? [];
        for (var i = 0; i < expense.Count; i++)
        {
            check.Month($"{prefix}extraExpense[{i}].bulan", expense[i].Bulan)
                .NotBefore($"{prefix}extraExpense[{i}].bulan", expense[i].Bulan, current, "Bulan tidak boleh sebelum bulan berjalan.");
        }

        var loans = input.Loans ?? [];
        for (var i = 0; i < loans.Count; i++)
        {
            var loan = loans[i];
            var path = $"{prefix}loans[{i}].";
            check.Month(path + "bulanCair", loan.BulanCair)
                .NotBefore(path + "bulanCair", loan.BulanCair, current, "Bulan cair tidak boleh sebelum bulan berjalan.");
            check.Month(path + "bulanCicilanPertama", loan.BulanCicilanPertama);
            if (loan.BulanCicilanPertama is { } first && loan.TenorBulan is { } tenor and > 0)
            {
                check.Month(path + "tenorBulan", first.AddMonths(tenor - 1));
            }

            var schedule = loan.JadwalKembali ?? [];
            for (var j = 0; j < schedule.Count; j++)
            {
                check.Month($"{path}jadwalKembali[{j}].bulan", schedule[j].Bulan);
            }
        }

        check.ThrowIfInvalid();
    }

    private static void Check(ScenarioInputDto input, string prefix, Dictionary<Guid, Loan> loans, HashSet<Guid> platforms)
    {
        var failures = new List<ValidationFailure>();

        foreach (var id in (input.ExcludeLoanIds ?? []).Concat(input.IncludeLoanIds ?? []).Concat(input.ExcludePlatformIds ?? [])
                     .Concat((input.Overrides ?? []).Select(o => o.PlatformId!.Value)).Distinct())
        {
            if (!loans.ContainsKey(id) && !platforms.Contains(id))
            {
                throw new NotFoundException($"Data dengan id {id} tidak ditemukan.");
            }
        }

        foreach (var id in input.ExcludeLoanIds ?? [])
        {
            if (!loans.TryGetValue(id, out var loan))
            {
                throw new NotFoundException($"Pinjaman {id} tidak ditemukan.");
            }

            if (loan.Status is not (LoanStatus.Aktif or LoanStatus.Lunas))
            {
                failures.Add(new ValidationFailure($"{prefix}excludeLoanIds", "Hanya pinjaman aktif atau lunas yang bisa dikeluarkan dari baseline."));
            }
        }

        foreach (var id in input.IncludeLoanIds ?? [])
        {
            if (!loans.TryGetValue(id, out var loan))
            {
                throw new NotFoundException($"Pinjaman {id} tidak ditemukan.");
            }

            if (loan.Status != LoanStatus.Rencana)
            {
                failures.Add(new ValidationFailure($"{prefix}includeLoanIds", "Hanya pinjaman berstatus rencana yang bisa ditambahkan."));
            }
        }

        foreach (var id in input.ExcludePlatformIds ?? [])
        {
            if (!platforms.Contains(id))
            {
                throw new NotFoundException($"Platform {id} tidak ditemukan.");
            }
        }

        foreach (var o in input.Overrides ?? [])
        {
            if (!platforms.Contains(o.PlatformId!.Value))
            {
                throw new NotFoundException($"Platform {o.PlatformId} tidak ditemukan.");
            }
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }
    }

    private static LoanSpec ToSpec(Loan loan) => new(
        loan.Tipe,
        loan.Cair,
        loan.BulanCair,
        loan.Cicilan,
        loan.TenorBulan,
        loan.BulanCicilanPertama,
        loan.JadwalKembali?.Select(r => (r.Bulan, r.Nominal)).ToList(),
        loan.PlatformCairId,
        loan.PlatformCicilanId,
        loan.Pokok,
        loan.TotalKembali,
        loan.Nama);

    private static T Guarded<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (CashflowRangeException)
        {
            throw new ValidationException([new ValidationFailure("scenario", "Rentang bulan skenario terlalu panjang.")]);
        }
    }

    private static ScenarioResultDto ToDto(ScenarioResult r) => new(
        r.Months.Select(m => new ScenarioMonthDto(
            m.Bulan,
            m.Masuk,
            m.Keluar,
            m.Saldo,
            m.Status,
            m.ByJenis.ToDictionary(kv => SnakeCase.From(kv.Key.ToString()), kv => kv.Value),
            m.Lines.Select(l => new ScenarioLineDto(l.Label, l.Jenis, l.Nominal, l.Source)).ToList(),
            m.Terbayar.ToDictionary(kv => SnakeCase.From(kv.Key.ToString()), kv => kv.Value),
            m.Penyesuaian,
            m.KeTabungan)).ToList(),
        new MonthSaldoDto(r.SaldoTerendah.Bulan, r.SaldoTerendah.Saldo),
        r.BulanMinus,
        r.BulanDiBawahBuffer,
        r.TotalBiayaUtang,
        r.BiayaPerPinjaman,
        r.Cicilan,
        new MonthSaldoDto(r.SaldoAkhir.Bulan, r.SaldoAkhir.Saldo),
        r.Loans);
}
