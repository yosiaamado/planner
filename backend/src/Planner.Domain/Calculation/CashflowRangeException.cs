namespace Planner.Domain.Calculation;

public sealed class CashflowRangeException(int months)
    : ArgumentOutOfRangeException(null, $"Rentang {months} bulan melebihi batas {CashflowEngine.MaxMonths}.");
