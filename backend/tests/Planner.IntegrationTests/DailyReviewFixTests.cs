using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Daily;
using Planner.Application.Export;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.IntegrationTests;

public sealed class DailyReviewFixTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public DailyReviewFixTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private sealed class FakeUser(Guid userId) : ICurrentUser
    {
        public Guid UserId { get; } = userId;

        public Guid SessionId => Guid.Empty;

        public bool IsAuthenticated => true;
    }

    [Fact]
    public void MarkdownText_DropsInvisibleFormatCharacters()
    {
        MarkdownFormat.Text("a​b‮c\U000E0041").Should().Be("abc");
        MarkdownFormat.Text("x﻿y⁦z").Should().Be("xyz");
        MarkdownFormat.Text("ok \U0001F600").Should().Be("ok \U0001F600");
    }

    [Fact]
    public void MarkdownText_EscapesLinkImageAndHtmlSyntax()
    {
        MarkdownFormat.Text("![a](http://x)").Should().Be("\\!\\[a\\](http://x)");
        MarkdownFormat.Text("<img src=x>").Should().Be("\\<img src=x\\>");
    }

    [Fact]
    public async Task CategoryNameWithInvisibleCharacter_400()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var response = await seed.Client.PostAsync("/api/daily/categories", new { kind = "expense", name = "Ma​kan", icon = "utensils", warna = "#112233" });

        await response.AssertProblemAsync(System.Net.HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task UniqueViolation_ExposesSqlState23505_ButOtherDbErrorsAreNotNameTaken()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        DailyCategory Make(string name) => new()
        {
            UserId = seed.UserId, Kind = DailyKind.Expense, Name = name, NameNormalized = name.ToLowerInvariant(), Icon = "utensils",
            Warna = "#112233", SortOrder = 1, CreatedAt = TestClock.Start, UpdatedAt = TestClock.Start,
        };

        var duplicate = await _factory.WithDbAsync(seed.UserId, async db =>
        {
            db.DailyCategories.Add(Make("Unik"));
            await db.SaveChangesAsync();
            db.DailyCategories.Add(Make("Unik"));
            return await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        });
        duplicate.InnerException.Should().BeAssignableTo<DbException>().Which.SqlState.Should().Be("23505");

        var tooLong = new string('x', 41);
        var thrown = await _factory.WithDbAsync(seed.UserId, db =>
        {
            var service = new DailyCategoryService(
                db, _factory.Clock, new FakeUser(seed.UserId), new DailyCategoryDefaults(db, _factory.Clock, new FakeUser(seed.UserId)));
            return Assert.ThrowsAsync<DbUpdateException>(
                () => service.CreateAsync(new CreateDailyCategoryRequest("expense", tooLong, "utensils", "#112233"), CancellationToken.None));
        });
        thrown.Should().NotBeNull();
    }

    [Fact]
    public async Task PlatformMonth_CapsEntries_ButTotalsCoverEverything()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var biaya = seed.PlatformIds["Biaya hidup"];
        await _factory.SetLinksAsync(seed.UserId, biaya, seed.PlatformIds["Pemasukan lain"]);
        var makan = await _factory.AddCategoryAsync(seed.UserId, "Makan", sortOrder: 1);
        const int count = 2_001;
        await _factory.WithDbAsync(seed.UserId, async db =>
        {
            for (var i = 0; i < count; i++)
            {
                db.Transactions.Add(new Transaction
                {
                    UserId = seed.UserId, PlatformId = biaya, Tanggal = new DateOnly(2026, 12, 1 + i % 28), BulanAnggaran = YearMonth.Parse("2026-12"),
                    Nominal = 1_000, DailyCategoryId = makan, CreatedAt = TestClock.Start, UpdatedAt = TestClock.Start,
                });
            }

            await db.SaveChangesAsync();
            return 0;
        });

        var body = await (await seed.Client.GetAsync($"/api/daily/platform-month?platformId={biaya}&bulan=2026-12")).ReadJsonAsync();

        body.GetProperty("truncated").GetBoolean().Should().BeTrue();
        body.GetProperty("days").EnumerateArray().Sum(d => d.GetProperty("entries").GetArrayLength()).Should().Be(2_000);
        body.GetProperty("dailyTotal").GetInt64().Should().Be(count * 1_000L);
        body.GetProperty("categories")[0].GetProperty("count").GetInt32().Should().Be(count);
        body.GetProperty("days").EnumerateArray().Sum(d => d.GetProperty("total").GetInt64()).Should().Be(count * 1_000L);
    }

    [Fact]
    public async Task PlatformMonth_UnderTheCap_NotTruncated()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var biaya = seed.PlatformIds["Biaya hidup"];
        await _factory.SetLinksAsync(seed.UserId, biaya, seed.PlatformIds["Pemasukan lain"]);

        var body = await (await seed.Client.GetAsync($"/api/daily/platform-month?platformId={biaya}&bulan=2026-12")).ReadJsonAsync();

        body.GetProperty("truncated").GetBoolean().Should().BeFalse();
    }
}
