using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Domain.Common;

namespace Planner.Application.Common;

public sealed class MonthBoundsGuard(IAppDbContext db, BudgetCycle cycle) : IApplicationService
{
    public async Task<MonthBoundsCheck> BeginAsync(CancellationToken ct)
    {
        var settings = await db.Settings.AsNoTracking().FirstOrDefaultAsync(ct);
        return new MonthBoundsCheck(settings?.BulanMulaiRencana ?? await cycle.CurrentMonthAsync(ct));
    }
}

public sealed class MonthBoundsCheck(YearMonth start)
{
    private readonly Dictionary<string, string[]> _errors = [];

    public MonthBoundsCheck Month(string field, YearMonth? month)
    {
        if (month is { } m && !MonthBounds.IsAllowed(m, start))
        {
            _errors.TryAdd(field, [$"Bulan harus antara {MonthBounds.Min(start)} dan {MonthBounds.Max(start)}."]);
        }

        return this;
    }

    public MonthBoundsCheck NotBefore(string field, YearMonth? month, YearMonth earliest, string message)
    {
        if (month is { } m && m < earliest)
        {
            _errors.TryAdd(field, [message]);
        }

        return this;
    }

    // Read-only windows may start before the plan (their rows are empty); only the far future can overflow the engine range.
    public MonthBoundsCheck NotAfterWindow(string field, YearMonth month)
    {
        if (month > MonthBounds.Max(start))
        {
            _errors.TryAdd(field, [$"Bulan tidak boleh setelah {MonthBounds.Max(start)}."]);
        }

        return this;
    }

    public void ThrowIfInvalid()
    {
        if (_errors.Count > 0)
        {
            throw new DomainException(
                ErrorCodes.ValidationFailed,
                "Periksa kembali isian Anda.",
                new Dictionary<string, object?> { ["errors"] = _errors });
        }
    }
}
