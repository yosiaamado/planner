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

        // Next month's bills paid early from this month's salary leave the balance today, not on their due day.
        if (bulan >= YearMonth.From(today))
        {
            return today;
        }

        return new DateOnly(bulan.Year, bulan.Month, tanggalJatuhTempo is { } d ? DayOfMonth(bulan, d) : DateTime.DaysInMonth(bulan.Year, bulan.Month));
    }

    // The next budget month opens on payday: its gaji has arrived, and its bills and savings may already be paid from it.
    public static bool IsCheckWindowOpen(YearMonth bulan, DateOnly today, Jenis jenis, int? tanggalJatuhTempo, int tanggalBatasGaji)
    {
        var current = YearMonth.From(today);
        if (bulan <= current)
        {
            return true;
        }

        var payday = jenis == Jenis.Pemasukan ? tanggalJatuhTempo ?? tanggalBatasGaji : tanggalBatasGaji;
        return bulan == current.AddMonths(1) && today.Day >= DayOfMonth(current, payday);
    }

    private static int DayOfMonth(YearMonth month, int day) => Math.Clamp(day, 1, DateTime.DaysInMonth(month.Year, month.Month));
}
