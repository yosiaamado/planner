using Planner.Application.Export;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Savings;

internal static class SavingsLedger
{
    public static List<SavingsEntry> Order(IEnumerable<SavingsEntry> entries) =>
        entries.OrderBy(e => e.Tanggal).ThenBy(e => e.CreatedAt).ThenBy(e => e.Id).ToList();

    public static long Signed(SavingsEntry entry) => entry.Tipe == SavingsTipe.Setor ? entry.Nominal : -entry.Nominal;

    // balances[k] is the balance after the first k entries, so balances[0] is the opening balance.
    public static long[] Balances(long saldoAwal, IReadOnlyList<SavingsEntry> ordered)
    {
        var balances = new long[ordered.Count + 1];
        balances[0] = saldoAwal;
        for (var i = 0; i < ordered.Count; i++)
        {
            balances[i + 1] = balances[i] + Signed(ordered[i]);
        }

        return balances;
    }

    public static DateOnly? FirstNegative(long saldoAwal, IReadOnlyList<SavingsEntry> ordered)
    {
        var balances = Balances(saldoAwal, ordered);
        for (var i = 1; i < balances.Length; i++)
        {
            if (balances[i] < 0)
            {
                return ordered[i - 1].Tanggal;
            }
        }

        return null;
    }

    public static string ShortDate(DateOnly date) => $"{date.Day} {MarkdownFormat.ShortMonth(YearMonth.From(date))}";

    public static Dictionary<string, object?> TanggalExtension(DateOnly date) =>
        new() { ["tanggal"] = date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) };
}
