using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.Domain.Loans;

namespace Planner.Domain.Simulation;

public static class ScenarioCalculator
{
    public static ScenarioResult Run(
        CashflowInput baselineProyeksi,
        IReadOnlyDictionary<Guid, LoanSpec> loansById,
        IReadOnlyDictionary<Guid, IReadOnlyList<MonthAmount>> loanPlanItems,
        ScenarioInput input,
        long gajiDefault)
    {
        if (baselineProyeksi.Mode != CashflowMode.Proyeksi)
        {
            throw new ArgumentException("Baseline skenario harus mode Proyeksi.", nameof(baselineProyeksi));
        }

        var plan = baselineProyeksi.Plans
            .GroupBy(a => (a.PlatformId, a.Month))
            .ToDictionary(g => g.Key, g => g.Sum(a => a.Nominal));
        var known = baselineProyeksi.Platforms.Select(p => p.Id).ToHashSet();

        if (input.ExcludeLoanIds.Intersect(input.IncludeLoanIds).Any())
        {
            throw new ArgumentException("Pinjaman tidak boleh ada di excludeLoanIds dan includeLoanIds sekaligus.", nameof(input));
        }

        foreach (var id in input.ExcludeLoanIds.Distinct())
        {
            foreach (var item in ItemsOf(loanPlanItems, id))
            {
                plan[(item.PlatformId, item.Month)] = plan.GetValueOrDefault((item.PlatformId, item.Month)) - item.Nominal;
            }
        }

        if (plan.Values.Any(v => v < 0))
        {
            throw new ArgumentException("excludeLoanIds memuat pinjaman yang tidak ada di rencana baseline.", nameof(input));
        }

        var biaya = new List<LoanCost>();
        foreach (var id in input.IncludeLoanIds.Distinct())
        {
            foreach (var item in ItemsOf(loanPlanItems, id))
            {
                plan[(item.PlatformId, item.Month)] = plan.GetValueOrDefault((item.PlatformId, item.Month)) + item.Nominal;
            }

            var spec = loansById.TryGetValue(id, out var found)
                ? found
                : throw new ArgumentException($"Pinjaman {id} tidak dikenal.", nameof(loansById));
            var name = spec.Nama
                ?? baselineProyeksi.Platforms.FirstOrDefault(p => p.Id == spec.PlatformCicilanId)?.Name
                ?? id.ToString();
            biaya.Add(new LoanCost(name, LoanMath.Costs(spec).BiayaPinjaman));
        }

        var excluded = input.ExcludePlatformIds.ToHashSet();
        foreach (var key in plan.Keys.Where(k => excluded.Contains(k.PlatformId)).ToList())
        {
            plan.Remove(key);
        }

        foreach (var o in input.Overrides)
        {
            if (!known.Contains(o.PlatformId))
            {
                throw new ArgumentException($"Platform {o.PlatformId} pada overrides tidak dikenal.", nameof(input));
            }

            plan[(o.PlatformId, o.Bulan)] = o.Nominal;
        }

        var platforms = baselineProyeksi.Platforms.ToList();
        var resolved = new List<ResolvedLoan>();
        var instalments = new List<LoanInstalment>();
        foreach (var loan in input.Loans)
        {
            var (spec, summary) = Resolve(loan, platforms);
            foreach (var item in LoanPlanGenerator.Generate(spec))
            {
                plan[(item.PlatformId, item.Month)] = plan.GetValueOrDefault((item.PlatformId, item.Month)) + item.Nominal;
            }

            resolved.Add(summary);
            biaya.Add(new LoanCost(loan.Nama, LoanMath.Costs(spec).BiayaPinjaman));
            instalments.Add(new LoanInstalment(
                loan.Nama,
                summary.Cicilan,
                gajiDefault > 0 ? (double)summary.Cicilan / gajiDefault : 0));
        }

        AddLines(input.ExtraIncome, Jenis.PemasukanTambahan, platforms, plan);
        AddLines(input.ExtraExpense, Jenis.PengeluaranRutin, platforms, plan);

        var prepared = baselineProyeksi with
        {
            Platforms = platforms,
            Plans = plan.Where(kv => kv.Value != 0).Select(kv => new MonthAmount(kv.Key.PlatformId, kv.Key.Month, kv.Value)).ToList(),
            Actuals = baselineProyeksi.Actuals.Where(a => !excluded.Contains(a.PlatformId)).ToList(),
            PaidAdjustments = baselineProyeksi.PaidAdjustments.Where(p => !excluded.Contains(p.PlatformId)).ToHashSet(),
        };

        var cashflow = CashflowEngine.Compute(prepared);
        var windowStart = prepared.StartMonth > prepared.CurrentMonth ? prepared.StartMonth : prepared.CurrentMonth;
        var window = cashflow.Months.Where(m => m.Month >= windowStart).ToList();
        var order = platforms.Select((p, i) => (p.Id, Index: i)).ToDictionary(x => x.Id, x => x.Index);
        var byId = platforms.ToDictionary(p => p.Id);

        var actuals = prepared.Actuals.ToLookup(a => a.Month);

        var months = window.Select(m => new ScenarioMonth(
            m.Month,
            m.Masuk,
            m.Keluar,
            m.Saldo,
            m.Status,
            m.ByJenis,
            m.ByPlatform
                .OrderBy(kv => (int)byId[kv.Key].Jenis)
                .ThenBy(kv => order[kv.Key])
                .Select(kv => new ScenarioLine(
                    byId[kv.Key].Name,
                    byId[kv.Key].Jenis,
                    kv.Value,
                    byId[kv.Key].IsVirtual ? ScenarioLineSource.Scenario : ScenarioLineSource.Platform))
                .ToList(),
            Enum.GetValues<Jenis>().ToDictionary(j => j, j => actuals[m.Month].Where(a => byId[a.PlatformId].Jenis == j).Sum(a => a.Nominal)),
            m.Penyesuaian,
            m.MutasiTabungan + m.MutasiJoinPlan)).ToList();

        var lowest = window[0];
        foreach (var m in window)
        {
            if (m.Saldo < lowest.Saldo)
            {
                lowest = m;
            }
        }

        var last = window[^1];
        return new ScenarioResult(
            months,
            new MonthSaldo(lowest.Month, lowest.Saldo),
            window.Count(m => m.Saldo < 0),
            window.Count(m => m.Saldo >= 0 && m.Saldo < prepared.BufferMinimum),
            biaya.Sum(b => b.Biaya),
            biaya,
            instalments,
            new MonthSaldo(last.Month, last.Saldo),
            resolved);
    }

    private static IReadOnlyList<MonthAmount> ItemsOf(IReadOnlyDictionary<Guid, IReadOnlyList<MonthAmount>> items, Guid loanId) =>
        items.TryGetValue(loanId, out var found)
            ? found
            : throw new ArgumentException($"Item rencana pinjaman {loanId} tidak tersedia.", nameof(items));

    private static void AddLines(
        IReadOnlyList<ScenarioExtraLine> lines,
        Jenis jenis,
        List<PlatformRef> platforms,
        Dictionary<(Guid PlatformId, YearMonth Month), long> plan)
    {
        foreach (var line in lines)
        {
            var platform = new PlatformRef(Guid.CreateVersion7(), line.Label, jenis, IsVirtual: true);
            platforms.Add(platform);
            plan[(platform.Id, line.Bulan)] = line.Nominal;
        }
    }

    private static (LoanSpec Spec, ResolvedLoan Resolved) Resolve(ScenarioLoan loan, List<PlatformRef> platforms)
    {
        var cairPlatform = new PlatformRef(Guid.CreateVersion7(), loan.Nama, Jenis.PemasukanTambahan, IsVirtual: true);
        var cicilanPlatform = new PlatformRef(Guid.CreateVersion7(), loan.Nama, Jenis.CicilanUtang, IsVirtual: true);
        platforms.Add(cairPlatform);
        platforms.Add(cicilanPlatform);

        if (loan.Tipe == LoanTipe.Pribadi)
        {
            var cairPribadi = loan.Cair ?? throw new ArgumentException("Pinjaman pribadi wajib punya cair.", nameof(loan));
            var kembali = loan.TotalKembali ?? throw new ArgumentException("Pinjaman pribadi wajib punya totalKembali.", nameof(loan));
            var jadwal = loan.JadwalKembali ?? throw new ArgumentException("Pinjaman pribadi wajib punya jadwalKembali.", nameof(loan));
            var pribadi = new LoanSpec(
                LoanTipe.Pribadi, cairPribadi, loan.BulanCair, null, null, null, jadwal,
                cairPlatform.Id, cicilanPlatform.Id, null, kembali, loan.Nama);
            var peak = jadwal.Count == 0 ? 0 : jadwal.Max(r => r.Nominal);
            return (pribadi, new ResolvedLoan(loan.Nama, cairPribadi, cairPribadi, peak));
        }

        var pokok = loan.Pokok ?? throw new ArgumentException("Pinjaman institusi wajib punya pokok.", nameof(loan));
        long cair;
        long cicilan;
        if (loan.Scale is { } scale)
        {
            cair = LoanMath.Scale(pokok, scale.RefPokok, scale.RefCair);
            cicilan = LoanMath.Scale(pokok, scale.RefPokok, scale.RefCicilan);
        }
        else
        {
            cair = loan.Cair ?? throw new ArgumentException("Pinjaman institusi wajib punya cair atau scale.", nameof(loan));
            cicilan = loan.Cicilan ?? throw new ArgumentException("Pinjaman institusi wajib punya cicilan atau scale.", nameof(loan));
        }

        var institusi = new LoanSpec(
            LoanTipe.Institusi, cair, loan.BulanCair, cicilan, loan.TenorBulan, loan.BulanCicilanPertama, null,
            cairPlatform.Id, cicilanPlatform.Id, pokok, null, loan.Nama);
        return (institusi, new ResolvedLoan(loan.Nama, pokok, cair, cicilan));
    }
}
