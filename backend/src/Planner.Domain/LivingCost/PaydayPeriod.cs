using Planner.Domain.Common;

namespace Planner.Domain.LivingCost;

public static class PaydayPeriod
{
    public static (DateOnly Mulai, DateOnly Selesai) For(YearMonth bulan, int tanggalBatasGaji) =>
        (Start(bulan, tanggalBatasGaji), Start(bulan.AddMonths(1), tanggalBatasGaji).AddDays(-1));

    public static YearMonth MonthOf(DateOnly date, int tanggalBatasGaji)
    {
        var next = YearMonth.From(date).AddMonths(1);
        return date >= Start(next, tanggalBatasGaji) ? next : YearMonth.From(date);
    }

    private static DateOnly Start(YearMonth bulan, int tanggalBatasGaji)
    {
        var previous = bulan.AddMonths(-1);
        return new DateOnly(previous.Year, previous.Month, Math.Clamp(tanggalBatasGaji, 1, DateTime.DaysInMonth(previous.Year, previous.Month)));
    }
}
