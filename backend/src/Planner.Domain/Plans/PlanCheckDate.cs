using Planner.Domain.Common;

namespace Planner.Domain.Plans;

public static class PlanCheckDate
{
    public static DateOnly For(YearMonth bulan, DateOnly today, Jenis jenis, int? tanggalJatuhTempo, int tanggalBatasGaji)
    {
        if (jenis == Jenis.Pemasukan)
        {
            var previous = bulan.AddMonths(-1);
            return new DateOnly(previous.Year, previous.Month, DayOfMonth(previous, tanggalJatuhTempo ?? tanggalBatasGaji));
        }

        // Bills paid ahead leave the balance today, not on their due day.
        if (bulan >= YearMonth.From(today))
        {
            return today;
        }

        return new DateOnly(bulan.Year, bulan.Month, tanggalJatuhTempo is { } d ? DayOfMonth(bulan, d) : DateTime.DaysInMonth(bulan.Year, bulan.Month));
    }

    // Money going out can be paid ahead for any month. Income only opens once it can have arrived: next month's, from payday.
    public static bool IsCheckWindowOpen(YearMonth bulan, DateOnly today, Jenis jenis, int? tanggalJatuhTempo, int tanggalBatasGaji)
    {
        var current = YearMonth.From(today);
        if (bulan <= current || !jenis.IsIncome())
        {
            return true;
        }

        var payday = jenis == Jenis.Pemasukan ? tanggalJatuhTempo ?? tanggalBatasGaji : tanggalBatasGaji;
        return bulan == current.AddMonths(1) && today.Day >= DayOfMonth(current, payday);
    }

    private static int DayOfMonth(YearMonth month, int day) => Math.Clamp(day, 1, DateTime.DaysInMonth(month.Year, month.Month));
}
