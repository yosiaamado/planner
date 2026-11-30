namespace Planner.Domain.Bills;

public static class BillStatusCalculator
{
    public static BillEvaluation? Evaluate(long rencana, long realisasi, bool manualLunas)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(rencana);
        ArgumentOutOfRangeException.ThrowIfNegative(realisasi);

        if (rencana == 0)
        {
            return realisasi == 0 ? null : new BillEvaluation(BillStatus.TanpaRencana, 0, 0);
        }

        if (manualLunas)
        {
            return new BillEvaluation(BillStatus.Lunas, 0, Math.Max(0, realisasi - rencana));
        }

        if (realisasi == 0)
        {
            return new BillEvaluation(BillStatus.BelumBayar, rencana, 0);
        }

        if (realisasi < rencana)
        {
            return new BillEvaluation(BillStatus.Sebagian, rencana - realisasi, 0);
        }

        return realisasi == rencana
            ? new BillEvaluation(BillStatus.Lunas, 0, 0)
            : new BillEvaluation(BillStatus.LebihBayar, 0, realisasi - rencana);
    }

    public static bool MonthIsLunas(IEnumerable<BillEvaluation> bills) =>
        bills.All(b => b.Status is not (BillStatus.BelumBayar or BillStatus.Sebagian));
}
