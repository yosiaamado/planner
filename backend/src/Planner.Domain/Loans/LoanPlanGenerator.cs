using Planner.Domain.Calculation;
using Planner.Domain.Common;

namespace Planner.Domain.Loans;

public static class LoanPlanGenerator
{
    public static IReadOnlyList<MonthAmount> Generate(LoanSpec spec)
    {
        var items = new List<MonthAmount> { new(spec.PlatformCairId, spec.BulanCair, spec.Cair) };
        foreach (var (bulan, nominal) in Installments(spec))
        {
            items.Add(new MonthAmount(spec.PlatformCicilanId, bulan, nominal));
        }

        return items;
    }

    internal static IReadOnlyList<(YearMonth Bulan, long Nominal)> Installments(LoanSpec spec)
    {
        switch (spec.Tipe)
        {
            case LoanTipe.Institusi:
                if (spec.Cicilan is not { } cicilan || spec.TenorBulan is not { } tenor
                    || spec.BulanCicilanPertama is not { } first)
                {
                    throw new ArgumentException("Pinjaman institusi wajib punya cicilan, tenor, dan bulan cicilan pertama.", nameof(spec));
                }

                ArgumentOutOfRangeException.ThrowIfLessThan(tenor, 1);
                var rows = new List<(YearMonth Bulan, long Nominal)>(tenor);
                for (var i = 0; i < tenor; i++)
                {
                    rows.Add((first.AddMonths(i), cicilan));
                }

                return rows;
            case LoanTipe.Pribadi:
                return spec.JadwalKembali is { Count: > 0 } jadwal
                    ? jadwal.OrderBy(r => r.Bulan).ToList()
                    : throw new ArgumentException("Pinjaman pribadi wajib punya jadwal kembali.", nameof(spec));
            default:
                throw new ArgumentOutOfRangeException(nameof(spec), spec.Tipe, "Tipe pinjaman tidak dikenal.");
        }
    }
}
