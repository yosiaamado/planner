using Planner.Domain.Common;

namespace Planner.Application.Transactions;

public static class BudgetMonthRule
{
    // Salary paid on or after the cut-off day belongs to the next budget month; every other jenis stays in its own month.
    public static YearMonth Default(DateOnly tanggal, Jenis jenis, int tanggalBatasGaji)
    {
        var month = YearMonth.From(tanggal);
        return jenis == Jenis.Pemasukan && tanggal.Day >= tanggalBatasGaji ? month.AddMonths(1) : month;
    }

    public static YearMonth ForBalanceAdjustment(DateOnly tanggal, int tanggalBatasGaji) =>
        Default(tanggal, Jenis.Pemasukan, tanggalBatasGaji);
}
