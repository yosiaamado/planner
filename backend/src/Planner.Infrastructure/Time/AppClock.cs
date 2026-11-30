using Planner.Application.Abstractions;
using Planner.Domain.Common;

namespace Planner.Infrastructure.Time;

public sealed class AppClock : IAppClock
{
    public DateTimeOffset Now => JakartaTime.ToLocal(DateTimeOffset.UtcNow);

    public DateOnly Today => DateOnly.FromDateTime(Now.DateTime);

    public YearMonth CurrentMonth => YearMonth.From(Today);
}
