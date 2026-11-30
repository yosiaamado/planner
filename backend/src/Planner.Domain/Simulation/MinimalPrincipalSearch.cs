using Planner.Domain.Calculation;
using Planner.Domain.Loans;

namespace Planner.Domain.Simulation;

public sealed record MinimalPrincipalResult(bool Found, long? Pokok, long? Cair, long? Cicilan, MonthSaldo? SaldoTerendah, int Checked);

public static class MinimalPrincipalSearch
{
    private const long MaxCandidates = 10_000;

    public static MinimalPrincipalResult Find(
        CashflowInput baselineProyeksi,
        IReadOnlyDictionary<Guid, LoanSpec> loansById,
        IReadOnlyDictionary<Guid, IReadOnlyList<MonthAmount>> loanPlanItems,
        ScenarioInput input,
        long gajiDefault,
        int loanIndex,
        long step,
        long maxPokok)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(step);
        ArgumentOutOfRangeException.ThrowIfNegative(maxPokok);
        if (loanIndex < 0 || loanIndex >= input.Loans.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(loanIndex), "loanIndex di luar daftar pinjaman skenario.");
        }

        var target = input.Loans[loanIndex];
        if (target.Scale is null)
        {
            throw new ArgumentException("Pinjaman yang dicari pokok minimalnya harus memakai scale.", nameof(input));
        }

        if ((maxPokok / step) + 1 > MaxCandidates)
        {
            throw new ArgumentOutOfRangeException(nameof(step), $"Lebih dari {MaxCandidates} kandidat pokok; perbesar step.");
        }

        var checkedCount = 0;
        for (var pokok = 0L; pokok <= maxPokok; pokok += step)
        {
            checkedCount++;
            var loans = input.Loans.ToList();
            if (pokok == 0)
            {
                loans.RemoveAt(loanIndex);
            }
            else
            {
                loans[loanIndex] = target with { Pokok = pokok };
            }

            var result = ScenarioCalculator.Run(
                baselineProyeksi, loansById, loanPlanItems, input with { Loans = loans }, gajiDefault);
            if (result.SaldoTerendah.Saldo < baselineProyeksi.BufferMinimum)
            {
                continue;
            }

            if (pokok == 0)
            {
                return new MinimalPrincipalResult(true, 0, 0, 0, result.SaldoTerendah, checkedCount);
            }

            var resolved = result.Loans[loanIndex];
            return new MinimalPrincipalResult(true, resolved.Pokok, resolved.Cair, resolved.Cicilan, result.SaldoTerendah, checkedCount);
        }

        return new MinimalPrincipalResult(false, null, null, null, null, checkedCount);
    }
}
