using Microsoft.EntityFrameworkCore;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.IntegrationTests;

// Inserts daily rows straight through the DbContext so BE-3 read-side tests do not depend on the daily write endpoints.
public static class DailyRowsSeed
{
    public static async Task SetLinksAsync(this ApiFactory factory, Guid userId, Guid? expensePlatformId, Guid? incomePlatformId) =>
        await factory.WithDbAsync(userId, async db =>
        {
            var settings = await db.Settings.SingleAsync();
            settings.DailyExpensePlatformId = expensePlatformId;
            settings.DailyIncomePlatformId = incomePlatformId;
            await db.SaveChangesAsync();
            return 0;
        });

    public static async Task<Guid> AddCategoryAsync(
        this ApiFactory factory, Guid userId, string name, DailyKind kind = DailyKind.Expense, int sortOrder = 1) =>
        await factory.WithDbAsync(userId, async db =>
        {
            var category = new DailyCategory
            {
                UserId = userId,
                Kind = kind,
                Name = name,
                NameNormalized = name.ToLowerInvariant(),
                Icon = "utensils",
                Warna = "#F97316",
                SortOrder = sortOrder,
                CreatedAt = TestClock.Start,
                UpdatedAt = TestClock.Start,
            };
            db.DailyCategories.Add(category);
            await db.SaveChangesAsync();
            return category.Id;
        });

    public static async Task<Guid> AddEntryAsync(
        this ApiFactory factory, Guid userId, Guid platformId, Guid? categoryId, string tanggal, long nominal, string? catatan = null) =>
        await factory.WithDbAsync(userId, async db =>
        {
            var date = DateOnly.Parse(tanggal);
            var transaction = new Transaction
            {
                UserId = userId,
                PlatformId = platformId,
                DailyCategoryId = categoryId,
                Tanggal = date,
                BulanAnggaran = YearMonth.From(date),
                Nominal = nominal,
                Keterangan = catatan,
                CreatedAt = factory.Clock.Now,
                UpdatedAt = factory.Clock.Now,
            };
            db.Transactions.Add(transaction);
            await db.SaveChangesAsync();
            return transaction.Id;
        });

    public static async Task SetCategoryBudgetAsync(this ApiFactory factory, Guid userId, Guid categoryId, string bulan, long nominal) =>
        await factory.WithDbAsync(userId, async db =>
        {
            db.DailyCategoryBudgets.Add(new DailyCategoryBudget
            {
                UserId = userId, CategoryId = categoryId, Bulan = YearMonth.Parse(bulan), Nominal = nominal,
            });
            await db.SaveChangesAsync();
            return 0;
        });
}
