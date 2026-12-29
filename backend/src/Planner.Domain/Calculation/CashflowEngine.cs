using Planner.Domain.Common;

namespace Planner.Domain.Calculation;

public static class CashflowEngine
{
    public const int MaxMonths = 1200;
    private const int ProjectionMonthsAhead = 12;

    /// <summary>
    /// Ties the plan to real money: every month with a balance adjustment ends on its projected balance, so later plan
    /// months continue from what the user actually has instead of from an opening balance that has drifted.
    /// </summary>
    public static CashflowInput AnchorPlan(CashflowInput input)
    {
        var adjusted = (input.BalanceAdjustments ?? []).Select(a => a.Month).ToHashSet();
        if (adjusted.Count == 0)
        {
            return input;
        }

        var anchors = Compute(input with { Mode = CashflowMode.Proyeksi }).Months
            .Where(m => adjusted.Contains(m.Month))
            .ToDictionary(m => m.Month, m => new BalanceAnchor(m.Saldo, m.Tabungan));
        return input with { PlanAnchors = anchors };
    }

    public static CashflowResult Compute(CashflowInput input)
    {
        var jenisById = input.Platforms.ToDictionary(p => p.Id, p => p.Jenis);
        var plan = GroupByMonth(input.Plans, jenisById);
        var real = input.Mode == CashflowMode.Rencana
            ? new Dictionary<YearMonth, Dictionary<Guid, long>>()
            : GroupByMonth(input.Actuals, jenisById);

        var adjustmentByMonth = new Dictionary<YearMonth, long>();
        if (input.Mode != CashflowMode.Rencana && input.BalanceAdjustments is not null)
        {
            foreach (var adjustment in input.BalanceAdjustments)
            {
                if (adjustment.Month >= input.StartMonth)
                {
                    adjustmentByMonth[adjustment.Month] = adjustmentByMonth.GetValueOrDefault(adjustment.Month) + adjustment.Nominal;
                }
            }
        }

        var savingsPlanByMonth = new Dictionary<YearMonth, long>();
        foreach (var item in input.SavingsPlans ?? [])
        {
            savingsPlanByMonth[item.Month] = savingsPlanByMonth.GetValueOrDefault(item.Month) + item.Nominal;
        }

        var savingsActualByMonth = new Dictionary<YearMonth, (long Setor, long Tarik)>();
        foreach (var item in input.SavingsActuals ?? [])
        {
            var (setor, tarik) = savingsActualByMonth.GetValueOrDefault(item.Month);
            savingsActualByMonth[item.Month] = (setor + item.Setor, tarik + item.Tarik);
        }

        var joinPlanByMonth = new Dictionary<YearMonth, long>();
        foreach (var item in input.JoinPlanActuals ?? [])
        {
            joinPlanByMonth[item.Month] = joinPlanByMonth.GetValueOrDefault(item.Month) + item.Setor - item.Tarik;
        }

        var cicilanByMonth = new Dictionary<YearMonth, long>();
        YearMonth? lastCicilanMonth = null;
        foreach (var (month, cells) in plan)
        {
            long sum = 0;
            foreach (var (platformId, nominal) in cells)
            {
                if (jenisById[platformId] != Jenis.CicilanUtang)
                {
                    continue;
                }

                sum += nominal;
                if (nominal > 0 && (lastCicilanMonth is null || month > lastCicilanMonth.Value))
                {
                    lastCicilanMonth = month;
                }
            }

            if (sum != 0)
            {
                cicilanByMonth[month] = sum;
            }
        }

        var start = input.StartMonth;
        var lastAllowed = start.AddMonths(MaxMonths - 1);
        var end = input.CurrentMonth.AddMonths(ProjectionMonthsAhead);
        if (lastCicilanMonth is { } last && last > end)
        {
            end = last;
        }

        // Stored data can fall outside the window after bulan_mulai_rencana changes; clamp instead of failing.
        if (end > lastAllowed)
        {
            end = lastAllowed;
        }

        if (input.RequestedEnd is { } requested && requested > end)
        {
            if (requested > lastAllowed)
            {
                throw new CashflowRangeException(start.MonthsUntil(requested) + 1);
            }

            end = requested;
        }

        if (end < start)
        {
            end = start;
        }

        var count = start.MonthsUntil(end) + 1;

        var masuk = new long[count];
        var keluar = new long[count];
        var penyesuaian = new long[count];
        var saldo = new long[count];
        var mutasi = new long[count];
        var tabungan = new long[count];
        var mutasiJoinPlan = new long[count];
        var joinPlan = new long[count];
        var byJenis = new Dictionary<Jenis, long>[count];
        var byPlatform = new Dictionary<Guid, long>[count];
        var ids = new HashSet<Guid>();
        var running = input.SaldoAwal;
        var tab = input.SaldoAwalTabungan;
        var jp = input.JoinPlanAwal;

        for (var i = 0; i < count; i++)
        {
            var month = start.AddMonths(i);
            plan.TryGetValue(month, out var planCells);
            real.TryGetValue(month, out var realCells);
            ids.Clear();
            if (input.Mode != CashflowMode.Realisasi && planCells is not null)
            {
                ids.UnionWith(planCells.Keys);
            }

            if (input.Mode != CashflowMode.Rencana && realCells is not null)
            {
                ids.UnionWith(realCells.Keys);
            }

            var jenisTotals = new Dictionary<Jenis, long>
            {
                [Jenis.Pemasukan] = 0,
                [Jenis.PemasukanTambahan] = 0,
                [Jenis.BiayaTetap] = 0,
                [Jenis.PengeluaranRutin] = 0,
                [Jenis.CicilanUtang] = 0,
            };
            var platformTotals = new Dictionary<Guid, long>();
            foreach (var platformId in ids)
            {
                var planned = planCells?.GetValueOrDefault(platformId) ?? 0;
                var actual = realCells?.GetValueOrDefault(platformId) ?? 0;
                var value = ValueOf(input, month, platformId, jenisById[platformId], planned, actual);
                if (value == 0)
                {
                    continue;
                }

                platformTotals[platformId] = value;
                jenisTotals[jenisById[platformId]] += value;
            }

            masuk[i] = jenisTotals[Jenis.Pemasukan] + jenisTotals[Jenis.PemasukanTambahan];
            keluar[i] = jenisTotals[Jenis.BiayaTetap] + jenisTotals[Jenis.PengeluaranRutin] + jenisTotals[Jenis.CicilanUtang];
            penyesuaian[i] = adjustmentByMonth.GetValueOrDefault(month);
            mutasi[i] = MutasiOf(input, month, savingsPlanByMonth, savingsActualByMonth);
            mutasiJoinPlan[i] = joinPlanByMonth.GetValueOrDefault(month);
            running += masuk[i] - keluar[i] + penyesuaian[i] - mutasi[i] - mutasiJoinPlan[i];
            tab += mutasi[i];
            if (input.Mode == CashflowMode.Rencana && input.PlanAnchors?.GetValueOrDefault(month) is { } anchor)
            {
                penyesuaian[i] = anchor.Saldo - running;
                running = anchor.Saldo;
                tab = anchor.Tabungan;
            }

            tabungan[i] = tab;
            jp += mutasiJoinPlan[i];
            joinPlan[i] = jp;
            saldo[i] = running;
            byJenis[i] = jenisTotals;
            byPlatform[i] = platformTotals;
        }

        var aman = new long[count];
        var suffixMin = long.MaxValue;
        for (var i = count - 1; i >= 0; i--)
        {
            suffixMin = Math.Min(suffixMin, saldo[i]);
            aman[i] = Math.Max(0, suffixMin);
        }

        var cicilanAhead = 0L;
        foreach (var (month, sum) in cicilanByMonth)
        {
            if (month > end)
            {
                cicilanAhead += sum;
            }
        }

        var months = new MonthResult[count];
        for (var i = count - 1; i >= 0; i--)
        {
            var month = start.AddMonths(i);
            var expected = i == 0 ? aman[0] : aman[i] - aman[i - 1];
            months[i] = new MonthResult(
                month,
                masuk[i],
                keluar[i],
                // An anchor also corrects earlier months, so it moves the plan's balance but is not part of this month's flow.
                masuk[i] - keluar[i] + (input.Mode == CashflowMode.Rencana ? 0 : penyesuaian[i]),
                saldo[i],
                aman[i],
                expected,
                Math.Min(expected, input.TargetTabungan),
                cicilanAhead,
                StatusOf(saldo[i], input.BufferMinimum),
                byJenis[i],
                byPlatform[i],
                penyesuaian[i],
                mutasi[i],
                tabungan[i],
                saldo[i] + tabungan[i] + joinPlan[i],
                mutasiJoinPlan[i],
                joinPlan[i]);
            cicilanAhead += cicilanByMonth.GetValueOrDefault(month);
        }

        return new CashflowResult(start, end, months);
    }

    private static long MutasiOf(
        CashflowInput input,
        YearMonth month,
        Dictionary<YearMonth, long> plans,
        Dictionary<YearMonth, (long Setor, long Tarik)> actuals)
    {
        var planned = plans.GetValueOrDefault(month);
        var (setor, tarik) = actuals.GetValueOrDefault(month);
        switch (input.Mode)
        {
            case CashflowMode.Rencana:
                return planned;
            case CashflowMode.Realisasi:
                return setor - tarik;
            case CashflowMode.Proyeksi:
                if (month < input.CurrentMonth)
                {
                    return setor - tarik;
                }

                if (month == input.CurrentMonth)
                {
                    return (input.SavingsPaid?.Contains(month) == true ? setor : Math.Max(setor, planned)) - tarik;
                }

                return planned;
            default:
                throw new ArgumentOutOfRangeException(nameof(input), input.Mode, "Mode tidak dikenal.");
        }
    }

    private static MonthStatus StatusOf(long saldo, long buffer) =>
        saldo < 0 ? MonthStatus.Minus : saldo < buffer ? MonthStatus.DiBawahBuffer : MonthStatus.Aman;

    private static long ValueOf(CashflowInput input, YearMonth month, Guid platformId, Jenis jenis, long planned, long actual)
    {
        switch (input.Mode)
        {
            case CashflowMode.Rencana:
                return planned;
            case CashflowMode.Realisasi:
                return actual;
            case CashflowMode.Proyeksi:
                // Bills left open when payday starts a new month are still owed; an unspent daily budget is not.
                var arrears = month == input.CurrentMonth.AddMonths(-1) && !jenis.IsIncome() && platformId != input.DailyExpenseId;
                if (month < input.CurrentMonth && !arrears)
                {
                    return actual;
                }

                if (month <= input.CurrentMonth)
                {
                    return input.PaidAdjustments.Contains((platformId, month)) ? actual : Math.Max(actual, planned);
                }

                return planned;
            default:
                throw new ArgumentOutOfRangeException(nameof(input), input.Mode, "Mode tidak dikenal.");
        }
    }

    private static Dictionary<YearMonth, Dictionary<Guid, long>> GroupByMonth(
        IReadOnlyList<MonthAmount> amounts,
        Dictionary<Guid, Jenis> jenisById)
    {
        var grouped = new Dictionary<YearMonth, Dictionary<Guid, long>>();
        foreach (var amount in amounts)
        {
            if (!jenisById.ContainsKey(amount.PlatformId))
            {
                throw new ArgumentException($"Platform {amount.PlatformId} tidak ada di daftar platform input.", nameof(amounts));
            }

            if (!grouped.TryGetValue(amount.Month, out var cells))
            {
                cells = [];
                grouped[amount.Month] = cells;
            }

            cells[amount.PlatformId] = cells.GetValueOrDefault(amount.PlatformId) + amount.Nominal;
        }

        return grouped;
    }
}
