namespace Planner.Domain.Bills;

public enum BillStatus
{
    BelumBayar,
    Sebagian,
    Lunas,
    LebihBayar,
    TanpaRencana,
}

public sealed record BillEvaluation(BillStatus Status, long Sisa, long Lebih);
