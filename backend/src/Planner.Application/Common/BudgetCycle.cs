using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Domain.LivingCost;

namespace Planner.Application.Common;

/// <summary>The user's budget month: it starts on payday (tanggal batas gaji), not on the 1st.</summary>
public sealed class BudgetCycle(IAppDbContext db, IAppClock clock) : IApplicationService
{
    public async Task<int> CutoffAsync(CancellationToken ct) =>
        await db.Settings.AsNoTracking().Select(s => (int?)s.TanggalBatasGaji).FirstOrDefaultAsync(ct)
        ?? UserSettings.DefaultTanggalBatasGaji;

    public Task<YearMonth> CurrentMonthAsync(CancellationToken ct) => MonthOfAsync(clock.Today, ct);

    public async Task<YearMonth> MonthOfAsync(DateOnly tanggal, CancellationToken ct) =>
        PaydayPeriod.MonthOf(tanggal, await CutoffAsync(ct));

    // Reads another person's payday, so the settings query filter is bypassed on purpose; only the month leaves this method.
    public async Task<YearMonth> CurrentMonthOfUserAsync(Guid userId, CancellationToken ct)
    {
        var cutoff = await db.Settings.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.UserId == userId).Select(s => (int?)s.TanggalBatasGaji).FirstOrDefaultAsync(ct);
        return PaydayPeriod.MonthOf(clock.Today, cutoff ?? UserSettings.DefaultTanggalBatasGaji);
    }
}
