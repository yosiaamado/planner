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

        if (bulan == YearMonth.From(today))
        {
            return today;
        }

        return new DateOnly(bulan.Year, bulan.Month, tanggalJatuhTempo is { } d ? DayOfMonth(bulan, d) : DateTime.DaysInMonth(bulan.Year, bulan.Month));
    }

    // Gaji of the next budget month is received in the current calendar month, so it can be checked once payday arrives.
    public static bool IsCheckWindowOpen(YearMonth bulan, DateOnly today, Jenis jenis, int? tanggalJatuhTempo, int tanggalBatasGaji)
    {
        var current = YearMonth.From(today);
        return bulan <= current
            || (jenis == Jenis.Pemasukan && bulan == current.AddMonths(1)
                && today >= For(bulan, today, jenis, tanggalJatuhTempo, tanggalBatasGaji));
    }

    private static int DayOfMonth(YearMonth month, int day) => Math.Clamp(day, 1, DateTime.DaysInMonth(month.Year, month.Month));
}
