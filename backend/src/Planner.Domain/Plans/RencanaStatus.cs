namespace Planner.Domain.Plans;

public enum RencanaStatus
{
    Belum,
    Sebagian,
    Lunas,
    Lebih,
    TanpaRencana,
}

public sealed record RencanaEvaluation(RencanaStatus Status, long Sisa, long Lebih);
