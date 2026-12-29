using System.Globalization;
using System.Text;
using Planner.Application.Common;
using Planner.Domain.Bills;
using Planner.Domain.Calculation;
using Planner.Domain.Common;

namespace Planner.Application.Export;

public static class MarkdownFormat
{
    public const int MaxTextLength = 200;

    private static readonly string[] MonthNames =
    [
        "Januari", "Februari", "Maret", "April", "Mei", "Juni", "Juli", "Agustus", "September", "Oktober", "November", "Desember",
    ];

    private static readonly string[] MonthAbbreviations =
        ["Jan", "Feb", "Mar", "Apr", "Mei", "Jun", "Jul", "Agu", "Sep", "Okt", "Nov", "Des"];

    public static string Rupiah(long value)
    {
        var digits = value.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '.');
        return digits.StartsWith('-') ? "-Rp" + digits[1..] : "Rp" + digits;
    }

    public static string Month(YearMonth month) => $"{MonthNames[month.Month - 1]} {month.Year}";

    public static string ShortMonth(YearMonth month) => $"{MonthAbbreviations[month.Month - 1]} {month.Year}";

    public static string Date(DateOnly date) => $"{date.Day} {MonthNames[date.Month - 1]} {date.Year}";

    // Rates arrive as fractions (0.0704 = 7,04%).
    public static string Percent(double? fraction) =>
        fraction is { } f ? (f * 100).ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',') + "%" : "-";

    // The output is pasted into an AI prompt: user text must not start a new line, break a table cell or open an inline code span.
    public static string Text(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "";
        }

        var trimmed = value.Trim();
        if (trimmed.Length > MaxTextLength)
        {
            var cut = char.IsHighSurrogate(trimmed[MaxTextLength - 1]) ? MaxTextLength - 1 : MaxTextLength;
            trimmed = trimmed[..cut].TrimEnd();
        }

        var sb = new StringBuilder(trimmed.Length + 8);
        var lastWasSpace = false;
        foreach (var rune in trimmed.EnumerateRunes())
        {
            if (TextSafety.IsHidden(rune))
            {
                continue;
            }

            if (rune.Value > char.MaxValue)
            {
                lastWasSpace = false;
                sb.Append(rune.ToString());
                continue;
            }

            var c = (char)rune.Value;
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                if (!lastWasSpace)
                {
                    sb.Append(' ');
                }

                lastWasSpace = true;
                continue;
            }

            lastWasSpace = false;
            switch (c)
            {
                case '\\':
                    sb.Append("\\\\");
                    break;
                case '|':
                    sb.Append("\\|");
                    break;
                case '`':
                    sb.Append('\'');
                    break;
                case '[' or ']' or '!' or '<' or '>':
                    sb.Append('\\').Append(c);
                    break;
                default:
                    sb.Append(c);
                    break;
            }
        }

        return sb.ToString();
    }

    public static string Cell(string? value) => Text(value) is { Length: > 0 } text ? text : "-";

    public static string JenisLabel(Jenis jenis) => jenis switch
    {
        Jenis.Pemasukan => "Pemasukan",
        Jenis.PemasukanTambahan => "Pemasukan tambahan",
        Jenis.BiayaTetap => "Biaya tetap",
        Jenis.PengeluaranRutin => "Pengeluaran rutin",
        _ => "Cicilan utang",
    };

    public static string StatusLabel(MonthStatus status) => status switch
    {
        MonthStatus.Aman => "Aman",
        MonthStatus.DiBawahBuffer => "Di bawah buffer",
        _ => "MINUS",
    };

    public static string StatusLabel(BillStatus status) => status switch
    {
        BillStatus.BelumBayar => "Belum bayar",
        BillStatus.Sebagian => "Sebagian",
        BillStatus.Lunas => "Lunas",
        BillStatus.LebihBayar => "Lebih bayar",
        _ => "Tanpa rencana",
    };

    public static string StatusLabel(LoanStatus status) => status switch
    {
        LoanStatus.Rencana => "Rencana",
        LoanStatus.Aktif => "Aktif",
        LoanStatus.Lunas => "Lunas",
        _ => "Batal",
    };

    public static string TipeLabel(LoanTipe tipe) => tipe == LoanTipe.Institusi ? "Institusi" : "Pribadi";

    public static string Row(params string[] cells) => "| " + string.Join(" | ", cells) + " |";
}
