using FluentValidation;
using FluentValidation.Results;
using Planner.Domain.Calculation;
using Planner.Domain.Common;

namespace Planner.Application.Summary;

public sealed record SummaryQuery(CashflowMode Mode, YearMonth? From, YearMonth? To)
{
    public static SummaryQuery Parse(string? mode, string? from, string? to)
    {
        var failures = new List<ValidationFailure>();
        var parsedMode = CashflowMode.Proyeksi;
        if (mode is not null)
        {
            switch (mode)
            {
                case "rencana":
                    parsedMode = CashflowMode.Rencana;
                    break;
                case "realisasi":
                    parsedMode = CashflowMode.Realisasi;
                    break;
                case "proyeksi":
                    parsedMode = CashflowMode.Proyeksi;
                    break;
                default:
                    failures.Add(new ValidationFailure("mode", "Mode harus rencana, realisasi, atau proyeksi."));
                    break;
            }
        }

        var parsedFrom = ParseMonth(from, "from", failures);
        var parsedTo = ParseMonth(to, "to", failures);
        if (parsedFrom is { } f && parsedTo is { } t && f > t)
        {
            failures.Add(new ValidationFailure("from", "Bulan awal tidak boleh setelah bulan akhir."));
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        return new SummaryQuery(parsedMode, parsedFrom, parsedTo);
    }

    public static void EnsureRangeAllowed(YearMonth start, YearMonth? to)
    {
        if (to is { } end && start.MonthsUntil(end) + 1 > CashflowEngine.MaxMonths)
        {
            throw new ValidationException([new ValidationFailure("to", $"Rentang bulan melebihi {CashflowEngine.MaxMonths} bulan.")]);
        }
    }

    private static YearMonth? ParseMonth(string? value, string field, List<ValidationFailure> failures)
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
