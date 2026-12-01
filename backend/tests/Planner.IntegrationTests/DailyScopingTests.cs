using System.Net;

namespace Planner.IntegrationTests;

public sealed class DailyScopingTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public DailyScopingTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(DailyTestData.Dec10);
    }

    [Fact]
    public async Task SecondUser_CannotReadOrEditDailyData()
    {
        var owner = await BudgetSeedData.CreateAsync(_factory);
        var ownerMakan = await owner.Client.CategoryIdAsync("Makan");
        var entryId = await owner.Client.AddEntryAsync("2026-12-10", 45_000, ownerMakan);
        await owner.Client.PutAsync("/api/daily/budgets", new { bulan = "2026-12", items = new[] { new { categoryId = ownerMakan, nominal = 1_000L } } });

        var other = await BudgetSeedData.CreateAsync(_factory);
        var client = other.Client;
        var otherMakan = await client.CategoryIdAsync("Makan");

        otherMakan.Should().NotBe(ownerMakan);
        (await (await client.GetAsync("/api/daily/entries?bulan=2026-12")).ReadJsonAsync()).GetProperty("days").GetArrayLength().Should().Be(0);
        (await (await client.GetAsync("/api/daily/categories?includeArchived=true")).ReadJsonAsync()).EnumerateArray()
            .Select(c => c.GetProperty("id").GetGuid()).Should().NotContain(ownerMakan);
        (await (await client.GetAsync("/api/daily/budgets?bulan=2026-12")).ReadJsonAsync()).GetProperty("items").GetArrayLength().Should().Be(0);

        await (await client.PutAsync($"/api/daily/entries/{entryId}", new { tanggal = "2026-12-10", nominal = 1, categoryId = otherMakan })).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await client.DeleteAsync($"/api/daily/entries/{entryId}")).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await client.PostEntryAsync("2026-12-10", 1, ownerMakan)).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await client.PutAsync($"/api/daily/categories/{ownerMakan}", new { name = "X", icon = "coffee", warna = "#112233" })).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await client.PostAsync($"/api/daily/categories/{ownerMakan}/archive")).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await client.PostAsync($"/api/daily/categories/{ownerMakan}/unarchive")).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await client.PutAsync("/api/daily/budgets", new { bulan = "2026-12", items = new[] { new { categoryId = ownerMakan, nominal = 5L } } })).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await client.PutAsync("/api/daily/categories/order", new { kind = "expense", ids = new[] { ownerMakan } })).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await (await client.PutLinksAsync(owner.PlatformIds["Biaya hidup"], other.PlatformIds["Pemasukan lain"])).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");

        (await owner.Client.RealisasiAsync("Biaya hidup", "2026-12")).Should().Be(45_000);
        (await client.OverviewAsync()).GetProperty("spent").GetInt64().Should().Be(0);
    }
}
