using Planner.Domain.Entities;

namespace Planner.Domain.JoinPlans;

public static class JoinPlanMath
{
    public static int Persen(long total, long target)
    {
        if (total <= 0 || target <= 0)
        {
            return 0;
        }

        var percent = (Int128)total * 100 / target;
        return percent > int.MaxValue ? int.MaxValue : (int)percent;
    }

    public static bool Tercapai(long total, long target) => total >= target;

    public static bool RunningBalanceStaysNonNegative(IEnumerable<(SavingsTipe Tipe, long Nominal)> ordered)
    {
        long balance = 0;
        foreach (var (tipe, nominal) in ordered)
        {
            balance += tipe == SavingsTipe.Setor ? nominal : -nominal;
            if (balance < 0)
            {
                return false;
            }
        }

        return true;
    }
}
