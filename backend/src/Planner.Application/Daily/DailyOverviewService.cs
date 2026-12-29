using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Domain.Common;
using Planner.Domain.LivingCost;

namespace Planner.Application.Daily;

public sealed class DailyOverviewService(
    IAppDbContext db, IAppClock clock, DailyLinkResolver resolver, DailyCategoryDefaults defaults, MonthBoundsGuard bounds, BudgetCycle cycle)
    : IApplicationService
{
    private const string UncategorizedIcon = "circle-ellipsis";
    private const string UncategorizedWarna = "#94A3B8";

    public async Task<DailyOverviewDto> GetAsync(YearMonth? bulan, CancellationToken ct)
    {
        var batasGaji = await cycle.CutoffAsync(ct);
        var today = clock.Today;
        var current = PaydayPeriod.MonthOf(today, batasGaji);
        var month = bulan ?? current;
        (await bounds.BeginAsync(ct)).NotAfterWindow("bulan", month).ThrowIfInvalid();
        await defaults.EnsureAsync(ct);

        var resolved = await resolver.GetAsync(ct);
        var expenseId = resolved.Expense?.PlatformId;
        var incomeId = resolved.Income?.PlatformId;
        var isCurrent = month == current;
        var (mulai, selesai) = PaydayPeriod.For(month, batasGaji);
        var daysInMonth = selesai.DayNumber - mulai.DayNumber + 1;
        var remainingDays = isCurrent ? selesai.DayNumber - today.DayNumber + 1 : month > current ? daysInMonth : 0;

        var budget = await PlanTotalAsync(expenseId, month, ct);
        var incomeRencana = await PlanTotalAsync(incomeId, month, ct);
        var monthRows = await db.Transactions.AsNoTracking()
            .Where(t => t.BulanAnggaran == month && (t.PlatformId == expenseId || t.PlatformId == incomeId))
            .Select(t => new { t.PlatformId, t.Tanggal, t.Nominal, t.DailyCategoryId })
            .ToListAsync(ct);
        var expenseRows = monthRows.Where(t => t.PlatformId == expenseId).ToList();
        var incomeRows = monthRows.Where(t => t.PlatformId == incomeId).ToList();

        var spent = expenseRows.Sum(t => t.Nominal);
        var spentToday = isCurrent ? expenseRows.Where(t => t.Tanggal == today).Sum(t => t.Nominal) : 0;
        var sisaBulanIni = budget - spent;
        long? sisaPerHari = remainingDays == 0 ? null : sisaBulanIni <= 0 ? 0 : sisaBulanIni / remainingDays;
        long? jatahHariIni = isCurrent ? Math.Max(0, budget - (spent - spentToday)) / remainingDays : null;
        long? sisaHariIni = jatahHariIni - spentToday;

        // Entries recorded before months followed payday can sit in the last calendar days after the period; keep them visible.
        var lastDay = monthRows.Select(t => t.Tanggal)
            .Where(d => d > selesai && YearMonth.From(d) == month)
            .DefaultIfEmpty(selesai).Max();
        var perDay = Enumerable.Range(0, lastDay.DayNumber - mulai.DayNumber + 1).Select(offset =>
        {
            var date = mulai.AddDays(offset);
            return new DailyPerDayDto(
                date,
                expenseRows.Where(t => t.Tanggal == date).Sum(t => t.Nominal),
                incomeRows.Where(t => t.Tanggal == date).Sum(t => t.Nominal));
        }).ToList();

        var budgetRows = await db.DailyCategoryBudgets.AsNoTracking().Where(b => b.Bulan == month).ToDictionaryAsync(b => b.CategoryId, b => b.Nominal, ct);
        var spentByCategory = (await db.Transactions.AsNoTracking()
                .Where(t => t.BulanAnggaran == month && t.DailyCategoryId != null)
                .GroupBy(t => t.DailyCategoryId!.Value)
                .Select(g => new { g.Key, Total = g.Sum(t => t.Nominal) })
                .ToListAsync(ct))
            .ToDictionary(x => x.Key, x => x.Total);
        var categories = await db.DailyCategories.AsNoTracking().Where(c => c.Kind == DailyKind.Expense)
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync(ct);
        var perCategory = categories
            .Where(c => spentByCategory.GetValueOrDefault(c.Id) > 0 || budgetRows.ContainsKey(c.Id))
            .Select(c =>
            {
                var categorySpent = spentByCategory.GetValueOrDefault(c.Id);
                long? categoryBudget = budgetRows.TryGetValue(c.Id, out var b) ? b : null;
                return new DailyPerCategoryDto(
                    c.Id, c.Name, c.Icon, c.Warna, categorySpent, categoryBudget, categoryBudget - categorySpent, StatusOf(categorySpent, categoryBudget));
            })
            .ToList();

        var uncategorized = expenseRows.Where(t => t.DailyCategoryId is null).Sum(t => t.Nominal);
        if (expenseRows.Any(t => t.DailyCategoryId is null))
        {
            perCategory.Add(new DailyPerCategoryDto(
                null, "Tanpa kategori", UncategorizedIcon, UncategorizedWarna, uncategorized, null, null, CategoryBudgetStatus.TanpaBudget));
        }

        return new DailyOverviewDto(
            month, today, daysInMonth, remainingDays,
            new DailyLinksDto(Map(resolved.Expense), Map(resolved.Income)),
            budget, spent, spentToday, sisaBulanIni, sisaPerHari, jatahHariIni, sisaHariIni, spent > budget,
            new DailyIncomeDto(incomeRencana, incomeRows.Sum(t => t.Nominal)),
            perDay, perCategory, budgetRows.Values.Sum());
    }

    private static CategoryBudgetStatus StatusOf(long spent, long? budget) =>
        budget is not { } b ? CategoryBudgetStatus.TanpaBudget
        : spent > b ? CategoryBudgetStatus.Over
        : spent * 5 >= b * 4 ? CategoryBudgetStatus.Hampir
        : CategoryBudgetStatus.Aman;

    private async Task<long> PlanTotalAsync(Guid? platformId, YearMonth month, CancellationToken ct) =>
        platformId is { } id
            ? await db.PlanItems.AsNoTracking().Where(i => i.PlatformId == id && i.Bulan == month).SumAsync(i => i.Nominal, ct)
            : 0;

    private static DailyLinkRefDto? Map(DailyLinkInfo? i) => i is null ? null : new DailyLinkRefDto(i.PlatformId, i.Name, i.Jenis, i.Persisted);
}
