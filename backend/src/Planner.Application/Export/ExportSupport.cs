using FluentValidation;
using FluentValidation.Results;
using Planner.Domain.Common;

namespace Planner.Application.Export;

public sealed record ExportFile(byte[] Content, string ContentType, string FileName);

public static class ExportText
{
    private static readonly char[] FormulaTriggers = ['=', '+', '-', '@', '\t', '\r'];

    // Spreadsheet apps evaluate cells that start with these characters, so user-entered text is defused with a leading apostrophe.
    public static string Neutralize(string value) =>
        value.Length > 0 && FormulaTriggers.Contains(value[0]) ? "'" + value : value;

    public static string CsvCell(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "";
        }

        var safe = Neutralize(value);
        return safe.IndexOfAny([',', ';', '"', '\r', '\n']) >= 0 ? "\"" + safe.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : safe;
    }

    public static string DateStamp(DateOnly today) => today.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
}

public static class ExportQuery
{
    public static (YearMonth? From, YearMonth? To) ParseRange(string? from, string? to)
    {
        var failures = new List<ValidationFailure>();
        var parsedFrom = Parse(from, "from", failures);
        var parsedTo = Parse(to, "to", failures);
        if (parsedFrom is { } f && parsedTo is { } t && f > t)
        {
            failures.Add(new ValidationFailure("from", "Bulan awal tidak boleh setelah bulan akhir."));
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        return (parsedFrom, parsedTo);
    }

    private static YearMonth? Parse(string? value, string field, List<ValidationFailure> failures)
    {
        if (value is null)
        {
            return null;
        }

        if (YearMonth.TryParse(value, out var month))
        {
            return month;
        }

        failures.Add(new ValidationFailure(field, "Format bulan harus YYYY-MM."));
        return null;
    }
}
