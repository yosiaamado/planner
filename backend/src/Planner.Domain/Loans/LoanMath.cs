using Planner.Domain.Common;

namespace Planner.Domain.Loans;

public sealed record LoanCosts(long TotalDibayar, long BiayaPinjaman, long? PotonganAwal);

public sealed record LoanScheduleRow(YearMonth Bulan, long Nominal, long SisaUtangSetelah);

public enum CheaperLoan
{
    A,
    B,
    Sama,
}

public sealed record BreakEvenResult(double? BreakEvenMonths, long CostA, long CostB, CheaperLoan Cheaper);

public static class LoanMath
{
    private const int IrrMaxIterations = 200;
    private const double IrrTolerance = 1e-12;
    private const double IrrUpperLimit = 1e6;

    public static LoanCosts Costs(LoanSpec spec)
    {
        switch (spec.Tipe)
        {
            case LoanTipe.Institusi:
                if (spec.Cicilan is not { } cicilan || spec.TenorBulan is not { } tenor)
                {
                    throw new ArgumentException("Pinjaman institusi wajib punya cicilan dan tenor.", nameof(spec));
                }

                var total = checked(cicilan * tenor);
                return new LoanCosts(total, total - spec.Cair, spec.Pokok - spec.Cair);
            case LoanTipe.Pribadi:
                var kembali = spec.TotalKembali
                    ?? throw new ArgumentException("Pinjaman pribadi wajib punya total kembali.", nameof(spec));
                return new LoanCosts(kembali, kembali - spec.Cair, null);
            default:
                throw new ArgumentOutOfRangeException(nameof(spec), spec.Tipe, "Tipe pinjaman tidak dikenal.");
        }
    }

    public static IReadOnlyList<LoanScheduleRow> Schedule(LoanSpec spec)
    {
        var installments = LoanPlanGenerator.Installments(spec);
        var remaining = installments.Sum(r => r.Nominal);
        var rows = new List<LoanScheduleRow>(installments.Count);
        foreach (var (bulan, nominal) in installments)
        {
            remaining -= nominal;
            rows.Add(new LoanScheduleRow(bulan, nominal, remaining));
        }

        return rows;
    }

    public static double? MonthlyIrr(long cair, long cicilan, int tenor)
    {
        if (cair <= 0 || tenor <= 0)
        {
            return null;
        }

        if ((decimal)cicilan * tenor <= cair)
        {
            return 0;
        }

        double Gap(double rate)
        {
            double sum = 0;
            for (var t = 1; t <= tenor; t++)
            {
                sum += cicilan / Math.Pow(1 + rate, t);
            }

            return sum - cair;
        }

        double lo = 0;
        double hi = 1;
        while (Gap(hi) > 0 && hi < IrrUpperLimit)
        {
            hi *= 2;
        }

        for (var i = 0; i < IrrMaxIterations && hi - lo >= IrrTolerance; i++)
        {
            var mid = (lo + hi) / 2;
            if (Gap(mid) > 0)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }

        return lo;
    }

    public static double AnnualFromMonthly(double monthly) => Math.Pow(1 + monthly, 12) - 1;

    public static long Scale(long pokok, long refPokok, long refAmount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(refPokok);
        return (long)Math.Round((decimal)pokok * refAmount / refPokok, MidpointRounding.AwayFromZero);
    }

    public static BreakEvenResult BreakEven(long cairA, long cicilanA, long cairB, long cicilanB, int tenor)
    {
        var costA = (cicilanA * tenor) - cairA;
        var costB = (cicilanB * tenor) - cairB;
        double? months = cicilanA == cicilanB
            ? null
            : Math.Round((double)(cairA - cairB) / (cicilanA - cicilanB), 2, MidpointRounding.AwayFromZero);
        var cheaper = costA == costB ? CheaperLoan.Sama : costA < costB ? CheaperLoan.A : CheaperLoan.B;
        return new BreakEvenResult(months, costA, costB, cheaper);
    }
}
