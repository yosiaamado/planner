using System.Diagnostics;
using Planner.Domain.Calculation;
using Planner.Domain.Common;

namespace Planner.Domain.Tests;

public class EnginePerformanceTests
{
    [Fact]
    public void Compute_60Months50Platforms_Under200ms()
    {
        var start = new YearMonth(2026, 12);
        var platforms = Enumerable.Range(0, 50)
            .Select(i => new PlatformRef(Guid.CreateVersion7(), $"P{i}", (Jenis)(i % 4)))
            .ToList();
        var plans = platforms
            .SelectMany(p => Enumerable.Range(0, 60).Select(m => new MonthAmount(p.Id, start.AddMonths(m), 100_000 + (m * 1_000))))
            .ToList();
        var actuals = platforms
            .SelectMany(p => Enumerable.Range(0, 5).Select(m => new MonthAmount(p.Id, start.AddMonths(m), 50_000)))
            .ToList();
        var input = new CashflowInput(
            start, start, start.AddMonths(59), 1_000_000, 500_000, 3_000_000, CashflowMode.Proyeksi,
            platforms, plans, actuals, new HashSet<(Guid, YearMonth)>());

        CashflowEngine.Compute(input);
        var watch = Stopwatch.StartNew();
        var result = CashflowEngine.Compute(input);
        watch.Stop();

        result.Months.Should().HaveCount(60);
        watch.ElapsedMilliseconds.Should().BeLessThan(200);
    }
}
