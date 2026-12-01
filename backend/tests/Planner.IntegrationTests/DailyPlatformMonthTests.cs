using System.Net;
using System.Text.Json;

namespace Planner.IntegrationTests;

public sealed class DailyPlatformMonthTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public DailyPlatformMonthTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    [Fact]
    public async Task GroupsByDayAndCategory_TotalsMatchRealisasi()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var biaya = seed.PlatformIds["Biaya hidup"];
        await _factory.SetLinksAsync(seed.UserId, biaya, seed.PlatformIds["Pemasukan lain"]);
        var makan = await _factory.AddCategoryAsync(seed.UserId, "Makan", sortOrder: 1);
        var transport = await _factory.AddCategoryAsync(seed.UserId, "Transport", sortOrder: 2);
        await _factory.AddEntryAsync(seed.UserId, biaya, makan, "2026-12-10", 45_000, "Makan siang");
        await _factory.AddEntryAsync(seed.UserId, biaya, makan, "2026-12-10", 15_000);
        await _factory.AddEntryAsync(seed.UserId, biaya, transport, "2026-12-11", 30_000);
        await _factory.AddEntryAsync(seed.UserId, biaya, null, "2026-12-12", 10_000);
        await _factory.AddEntryAsync(seed.UserId, biaya, makan, "2027-01-05", 99_000);

        var body = await (await seed.Client.GetAsync($"/api/daily/platform-month?platformId={biaya}&bulan=2026-12")).ReadJsonAsync();

        body.GetProperty("platformName").GetString().Should().Be("Biaya hidup");
        body.GetProperty("kind").GetString().Should().Be("expense");
        body.GetProperty("bulan").GetString().Should().Be("2026-12");
        body.GetProperty("rencana").GetInt64().Should().Be(2_400_000);
        body.GetProperty("realisasi").GetInt64().Should().Be(100_000);
        body.GetProperty("dailyTotal").GetInt64().Should().Be(90_000);
        body.GetProperty("otherTotal").GetInt64().Should().Be(10_000);
        var days = body.GetProperty("days").EnumerateArray().ToList();
        days.Select(d => d.GetProperty("tanggal").GetString()).Should().Equal("2026-12-11", "2026-12-10");
        days.Select(d => d.GetProperty("total").GetInt64()).Should().Equal(30_000, 60_000);
        var entries = days[1].GetProperty("entries").EnumerateArray().ToList();
        entries.Should().HaveCount(2);
        entries.Select(e => e.GetProperty("nominal").GetInt64()).Should().BeEquivalentTo([45_000L, 15_000L]);
        var lunch = entries.Single(e => e.GetProperty("nominal").GetInt64() == 45_000);
        lunch.GetProperty("kind").GetString().Should().Be("expense");
        lunch.GetProperty("catatan").GetString().Should().Be("Makan siang");
        lunch.GetProperty("categoryName").GetString().Should().Be("Makan");
        lunch.GetProperty("categoryIcon").GetString().Should().Be("utensils");
        lunch.GetProperty("platformId").GetGuid().Should().Be(biaya);
        lunch.GetProperty("bulan").GetString().Should().Be("2026-12");
        var categories = body.GetProperty("categories").EnumerateArray().ToList();
        categories.Select(c => c.GetProperty("name").GetString()).Should().Equal("Makan", "Transport", "Tanpa kategori");
        categories.Select(c => c.GetProperty("total").GetInt64()).Should().Equal(60_000, 30_000, 10_000);
        categories.Select(c => c.GetProperty("count").GetInt32()).Should().Equal(2, 1, 1);
        categories[2].GetProperty("categoryId").ValueKind.Should().Be(JsonValueKind.Null);

        var summary = await (await seed.Client.GetAsync("/api/summary/platforms?from=2026-12&to=2026-12")).ReadJsonAsync();
        summary.EnumerateArray().Single(p => p.GetProperty("name").GetString() == "Biaya hidup")
            .GetProperty("months").GetProperty("2026-12").GetProperty("realisasi").GetInt64()
            .Should().Be(body.GetProperty("realisasi").GetInt64());
    }

    [Fact]
    public async Task IncomeLink_ReportsIncomeKind_WithoutOtherBucketWhenEmpty()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var lain = seed.PlatformIds["Pemasukan lain"];
        await _factory.SetLinksAsync(seed.UserId, seed.PlatformIds["Biaya hidup"], lain);
        var pemasukan = await _factory.AddCategoryAsync(seed.UserId, "Pemasukan", Planner.Domain.Common.DailyKind.Income);
        await _factory.AddEntryAsync(seed.UserId, lain, pemasukan, "2026-12-13", 150_000);

        var body = await (await seed.Client.GetAsync($"/api/daily/platform-month?platformId={lain}&bulan=2026-12")).ReadJsonAsync();

        body.GetProperty("kind").GetString().Should().Be("income");
        body.GetProperty("realisasi").GetInt64().Should().Be(150_000);
        body.GetProperty("otherTotal").GetInt64().Should().Be(0);
        body.GetProperty("categories").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task NotLinkedPlatform_422_AndNoPersistedLinkYet_422()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var biaya = seed.PlatformIds["Biaya hidup"];
        await _factory.SetLinksAsync(seed.UserId, null, null);

        var beforeLink = await seed.Client.GetAsync($"/api/daily/platform-month?platformId={biaya}&bulan=2026-12");
        await _factory.SetLinksAsync(seed.UserId, biaya, null);
        var other = await seed.Client.GetAsync($"/api/daily/platform-month?platformId={seed.PlatformIds["Kos"]}&bulan=2026-12");
        var linked = await seed.Client.GetAsync($"/api/daily/platform-month?platformId={biaya}&bulan=2026-12");

        await beforeLink.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "PLATFORM_NOT_DAILY_LINKED");
        await other.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "PLATFORM_NOT_DAILY_LINKED");
        linked.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task OtherUsersPlatform_404_UnknownPlatform_404_Anonymous_401()
    {
        var owner = await BudgetSeedData.CreateAsync(_factory);
        await _factory.SetLinksAsync(owner.UserId, owner.PlatformIds["Biaya hidup"], null);
        var intruder = await _factory.LoggedInClientAsync();

        var foreign = await intruder.GetAsync($"/api/daily/platform-month?platformId={owner.PlatformIds["Biaya hidup"]}&bulan=2026-12");
        var unknown = await intruder.GetAsync($"/api/daily/platform-month?platformId={Guid.NewGuid()}&bulan=2026-12");
        var anonymous = await _factory.CreateClient().GetAsync($"/api/daily/platform-month?platformId={Guid.NewGuid()}&bulan=2026-12");

        await foreign.AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await unknown.AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await anonymous.AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }

    [Theory]
    [InlineData("bulan=2026-12", "platformId")]
    [InlineData("platformId={id}", "bulan")]
    [InlineData("platformId={id}&bulan=2060-01", "bulan")]
    public async Task MissingOrOutOfWindowParams_400(string query, string field)
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        await _factory.SetLinksAsync(seed.UserId, seed.PlatformIds["Biaya hidup"], null);

        var response = await seed.Client.GetAsync("/api/daily/platform-month?" + query.Replace("{id}", seed.PlatformIds["Biaya hidup"].ToString(), StringComparison.Ordinal));

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty(field, out _).Should().BeTrue();
    }
}
