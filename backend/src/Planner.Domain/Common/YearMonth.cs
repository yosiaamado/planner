using System.Globalization;

namespace Planner.Domain.Common;

public readonly record struct YearMonth(int Year, int Month) : IComparable<YearMonth>
{
    public DateOnly FirstDay => new(Year, Month, 1);

    public static YearMonth Parse(string value) =>
        TryParse(value, out var result) ? result : throw new FormatException($"Bulan harus berformat YYYY-MM: {value}");

    public static bool TryParse(string? value, out YearMonth result)
    {
        result = default;
        if (value is not { Length: 7 } || value[4] != '-')
        {
            return false;
        }

        if (!int.TryParse(value.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            || !int.TryParse(value.AsSpan(5, 2), NumberStyles.None, CultureInfo.InvariantCulture, out var month)
            || year < 1 || month is < 1 or > 12)
        {
            return false;
        }

        result = new YearMonth(year, month);
        return true;
    }

    public static YearMonth From(DateOnly date) => new(date.Year, date.Month);

    public YearMonth AddMonths(int months)
    {
        var index = (Year * 12) + (Month - 1) + months;
        return new YearMonth(Math.DivRem(index, 12, out var rest), rest + 1);
    }

    public int MonthsUntil(YearMonth other) => ((other.Year - Year) * 12) + (other.Month - Month);

    public int CompareTo(YearMonth other) => -MonthsUntil(other).CompareTo(0);

    public override string ToString() => $"{Year:D4}-{Month:D2}";

    public static bool operator <(YearMonth left, YearMonth right) => left.CompareTo(right) < 0;

    public static bool operator <=(YearMonth left, YearMonth right) => left.CompareTo(right) <= 0;

    public static bool operator >(YearMonth left, YearMonth right) => left.CompareTo(right) > 0;

    public static bool operator >=(YearMonth left, YearMonth right) => left.CompareTo(right) >= 0;
}
