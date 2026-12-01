using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Planner.Application.Abstractions;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Infrastructure.Persistence;

namespace Planner.IntegrationTests;

public sealed class DailySchemaTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public DailySchemaTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private static DailyCategory NewCategory(Guid userId, string name, DailyKind kind = DailyKind.Expense) => new()
    {
        UserId = userId, Kind = kind, Name = name, NameNormalized = name.ToLowerInvariant(), Icon = "utensils", Warna = "#F97316",
        SortOrder = 1, CreatedAt = TestClock.Start, UpdatedAt = TestClock.Start,
    };

    private Task<T> WithDbAsync<T>(Guid userId, Func<AppDbContext, Task<T>> action) => _factory.WithDbAsync(userId, action);

    [Fact]
    public async Task Migration_AddsTablesColumnsAndKeepsExistingRows()
    {
        var data = await BudgetSeedData.CreateAsync(_factory);
        var userId = data.UserId;

        var tables = await _factory.QueryAsync(
            "select table_name from information_schema.tables where table_name in ('daily_categories','daily_category_budgets')");
        tables.Should().HaveCount(2);

        var columns = await _factory.QueryAsync(
            """
            select table_name, column_name, is_nullable from information_schema.columns
            where (table_name = 'transactions' and column_name = 'daily_category_id')
               or (table_name = 'settings' and column_name in ('daily_expense_platform_id','daily_income_platform_id'))
            """);
        columns.Should().HaveCount(3).And.OnlyContain(c => (string)c["is_nullable"]! == "YES");

        (await _factory.QueryAsync("select count(*) c from transactions where user_id = @u and daily_category_id is not null", ("u", userId)))
            .Single()["c"].Should().Be(0L);
        var settings = (await _factory.QueryAsync(
            "select daily_expense_platform_id, daily_income_platform_id from settings where user_id = @u", ("u", userId))).Single();
        settings["daily_expense_platform_id"].Should().BeNull();
        settings["daily_income_platform_id"].Should().BeNull();
        (await _factory.QueryAsync("select count(*) c from platforms where user_id = @u", ("u", userId))).Single()["c"].Should().NotBe(0L);
    }

    [Fact]
    public async Task Category_RoundTripsKindAsSnakeText_AndRejectsDuplicateNamePerKind()
    {
        var (userId, _) = await _factory.CreateUserAsync();
        await WithDbAsync(userId, async db =>
        {
            db.DailyCategories.AddRange(NewCategory(userId, "Makan"), NewCategory(userId, "Makan", DailyKind.Income));
            await db.SaveChangesAsync();
            return 0;
        });

        var stored = await _factory.QueryAsync("select kind from daily_categories where user_id = @u order by kind", ("u", userId));
        stored.Select(r => (string)r["kind"]!).Should().Equal("expense", "income");
        (await WithDbAsync(userId, db => db.DailyCategories.CountAsync(c => c.Kind == DailyKind.Income))).Should().Be(1);

        var duplicate = async () => await WithDbAsync(userId, async db =>
        {
            db.DailyCategories.Add(NewCategory(userId, "makan"));
            await db.SaveChangesAsync();
            return 0;
        });
        await duplicate.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Budget_RejectsZeroNominalAndSecondRowForSameMonth_AndCategoryDeleteIsRestricted()
    {
        var (userId, _) = await _factory.CreateUserAsync();
        var category = NewCategory(userId, "Makan");
        await WithDbAsync(userId, async db =>
        {
            db.DailyCategories.Add(category);
            db.DailyCategoryBudgets.Add(new DailyCategoryBudget { UserId = userId, CategoryId = category.Id, Bulan = new YearMonth(2026, 12), Nominal = 1_200_000 });
            await db.SaveChangesAsync();
            return 0;
        });

        var zero = async () => await WithDbAsync(userId, async db =>
        {
            db.DailyCategoryBudgets.Add(new DailyCategoryBudget { UserId = userId, CategoryId = category.Id, Bulan = new YearMonth(2027, 1), Nominal = 0 });
            await db.SaveChangesAsync();
            return 0;
        });
        await zero.Should().ThrowAsync<DbUpdateException>();

        var duplicateMonth = async () => await WithDbAsync(userId, async db =>
        {
            db.DailyCategoryBudgets.Add(new DailyCategoryBudget { UserId = userId, CategoryId = category.Id, Bulan = new YearMonth(2026, 12), Nominal = 5 });
            await db.SaveChangesAsync();
            return 0;
        });
        await duplicateMonth.Should().ThrowAsync<DbUpdateException>();

        var delete = async () => await WithDbAsync(userId, async db =>
        {
            db.DailyCategories.Remove(await db.DailyCategories.SingleAsync());
            await db.SaveChangesAsync();
            return 0;
        });
        await delete.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Transaction_DailyCategoryIsRestrictedAndOtherUsersCannotSeeCategories()
    {
        var data = await BudgetSeedData.CreateAsync(_factory);
        var (otherUserId, _) = await _factory.CreateUserAsync();
        var category = NewCategory(data.UserId, "Makan");
        var platformId = data.PlatformIds["Biaya hidup"];
        await WithDbAsync(data.UserId, async db =>
        {
            db.DailyCategories.Add(category);
            db.Transactions.Add(new Transaction
            {
                UserId = data.UserId, Tanggal = new DateOnly(2026, 12, 10), BulanAnggaran = new YearMonth(2026, 12), PlatformId = platformId,
                Nominal = 45_000, DailyCategoryId = category.Id, CreatedAt = TestClock.Start, UpdatedAt = TestClock.Start,
            });
            await db.SaveChangesAsync();
            return 0;
        });

        var delete = async () => await WithDbAsync(data.UserId, async db =>
        {
            db.DailyCategories.Remove(await db.DailyCategories.SingleAsync());
            await db.SaveChangesAsync();
            return 0;
        });
        await delete.Should().ThrowAsync<DbUpdateException>();
        (await WithDbAsync(otherUserId, db => db.DailyCategories.CountAsync())).Should().Be(0);
    }
}
