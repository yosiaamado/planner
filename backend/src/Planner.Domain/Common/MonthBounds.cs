namespace Planner.Domain.Common;

/// <summary>
/// Shared allowed range for any month that feeds the cashflow engine
/// (plan cells, loan months, repayment schedule, transaction bulan anggaran, seed/backup import).
/// Keeps the engine range well under <c>CashflowEngine.MaxMonths</c> so a typo such as "2207-01"
/// is rejected as a 400 instead of surfacing as a 500.
/// Legacy (history) months are exempt: they never reach the engine.
/// </summary>
public static class MonthBounds
{
    public const int MonthsBeforeStart = 120;
    public const int MonthsAfterStart = 240;

    /// <param name="month">The month to check.</param>
    /// <param name="bulanMulaiRencana">settings.bulan_mulai_rencana of the user.</param>
    public static bool IsAllowed(YearMonth month, YearMonth bulanMulaiRencana) =>
        month >= bulanMulaiRencana.AddMonths(-MonthsBeforeStart)
        && month <= bulanMulaiRencana.AddMonths(MonthsAfterStart);

    public static YearMonth Min(YearMonth bulanMulaiRencana) => bulanMulaiRencana.AddMonths(-MonthsBeforeStart);

    public static YearMonth Max(YearMonth bulanMulaiRencana) => bulanMulaiRencana.AddMonths(MonthsAfterStart);
}
