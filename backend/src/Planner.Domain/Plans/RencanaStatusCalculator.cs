using Planner.Domain.Bills;

namespace Planner.Domain.Plans;

public static class RencanaStatusCalculator
{
    public static RencanaEvaluation? Evaluate(long rencana, long realisasi, bool manualLunas)
    {
        var bill = BillStatusCalculator.Evaluate(rencana, realisasi, manualLunas);
        if (bill is null)
        {
            return null;
        }

        var status = bill.Status switch
        {
            BillStatus.BelumBayar => RencanaStatus.Belum,
            BillStatus.Sebagian => RencanaStatus.Sebagian,
            BillStatus.Lunas => RencanaStatus.Lunas,
            BillStatus.LebihBayar => RencanaStatus.Lebih,
            BillStatus.TanpaRencana => RencanaStatus.TanpaRencana,
            _ => throw new ArgumentOutOfRangeException(nameof(rencana), bill.Status, "Status tagihan tidak dikenal."),
        };
        return new RencanaEvaluation(status, bill.Sisa, bill.Lebih);
    }
}
