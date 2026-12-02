using Planner.Domain.Common;
using Planner.Domain.LivingCost;

namespace Planner.Application.Transactions;

public static class BudgetMonthRule
{
    // Salary paid on or after the cut-off day (clamped to short months, like PaydayPeriod) belongs to the next budget month; every other jenis stays in its own month.
    public static YearMonth Default(DateOnly tanggal, Jenis jenis, int tanggalBatasGaji)
    {
        return jenis == Jenis.Pemasukan ? PaydayPeriod.MonthOf(tanggal, tanggalBatasGaji) : YearMonth.From(tanggal);
    }

    public static YearMonth ForBalanceAdjustment(DateOnly tanggal, int tanggalBatasGaji) =>
        Default(tanggal, Jenis.Pemasukan, tanggalBatasGaji);
}
