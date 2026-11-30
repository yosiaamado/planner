using Planner.Application.Abstractions;
using Planner.Domain.Common;

namespace Planner.IntegrationTests;

public sealed class TestClock : IAppClock
{
    public static readonly DateTimeOffset Start = new(2026, 12, 1, 9, 0, 0, TimeSpan.FromHours(7));

    private readonly Lock _gate = new();
    private DateTimeOffset _now = Start;

    public DateTimeOffset Now
    {
        get
        {
            lock (_gate)
            {
                return _now;
            }
        }
    }

    public DateOnly Today => DateOnly.FromDateTime(Now.DateTime);

    public YearMonth CurrentMonth => YearMonth.From(Today);

    public void Set(DateTimeOffset value)
    {
        lock (_gate)
        {
            _now = JakartaTime.ToLocal(value);
        }
    }

    public void Advance(TimeSpan span)
    {
        lock (_gate)
        {
            _now += span;
        }
    }
}
