using System.Net;

namespace Planner.IntegrationTests;

public sealed class DailyEntryTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public DailyEntryTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(DailyTestData.Dec10);
    }

    [Fact]
    public async Task CreateExpense_LandsOnExpenseLink_BulanFromTanggal()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var makan = await seed.Client.CategoryIdAsync("Makan");

        var response = await seed.Client.PostEntryAsync("2026-12-10", 45_000, makan, "  Makan siang ");

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.ReadJsonAsync();
        body.GetProperty("kind").GetString().Should().Be("expense");
        body.GetProperty("bulan").GetString().Should().Be("2026-12");
        body.GetProperty("catatan").GetString().Should().Be("Makan siang");
        body.GetProperty("categoryName").GetString().Should().Be("Makan");
        body.GetProperty("categoryIcon").GetString().Should().Be("utensils");
        body.GetProperty("platformId").GetGuid().Should().Be(seed.PlatformIds["Biaya hidup"]);
        (await seed.Client.RealisasiAsync("Biaya hidup", "2026-12")).Should().Be(45_000);
    }

    [Fact]
    public async Task CreateIncome_LandsOnIncomeLink()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var pemasukan = await seed.Client.CategoryIdAsync("Pemasukan", "income");

        var body = await (await seed.Client.PostEntryAsync("2026-12-08", 150_000, pemasukan)).ReadJsonAsync();

        body.GetProperty("kind").GetString().Should().Be("income");
        body.GetProperty("platformId").GetGuid().Should().Be(seed.PlatformIds["Pemasukan lain"]);
        (await seed.Client.RealisasiAsync("Pemasukan lain", "2026-12")).Should().Be(150_000);
    }

    [Fact]
    public async Task FirstEntry_PersistsAutoPickedLink_OnlyForThatKind()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var before = await (await seed.Client.GetAsync("/api/daily/links")).ReadJsonAsync();
        before.GetProperty("expense").GetProperty("persisted").GetBoolean().Should().BeFalse();
        await seed.Client.AddEntryAsync("2026-12-10", 1_000, await seed.Client.CategoryIdAsync("Makan"));

        var after = await (await seed.Client.GetAsync("/api/daily/links")).ReadJsonAsync();

        after.GetProperty("expense").GetProperty("persisted").GetBoolean().Should().BeTrue();
        after.GetProperty("expense").GetProperty("name").GetString().Should().Be("Biaya hidup");
        after.GetProperty("income").GetProperty("persisted").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task ChangeCategoryToIncome_MovesPlatform()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var makan = await seed.Client.CategoryIdAsync("Makan");
        var pemasukan = await seed.Client.CategoryIdAsync("Pemasukan", "income");
        var id = await seed.Client.AddEntryAsync("2026-12-10", 45_000, makan);

        var response = await seed.Client.PutAsync($"/api/daily/entries/{id}", new { tanggal = "2026-12-11", nominal = 50_000, categoryId = pemasukan, catatan = "Bonus" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync();
        body.GetProperty("kind").GetString().Should().Be("income");
        body.GetProperty("platformId").GetGuid().Should().Be(seed.PlatformIds["Pemasukan lain"]);
        (await seed.Client.RealisasiAsync("Biaya hidup", "2026-12")).Should().Be(0);
        (await seed.Client.RealisasiAsync("Pemasukan lain", "2026-12")).Should().Be(50_000);
    }

    [Fact]
    public async Task ArchivedCategory_422_ButEditingEntryKeepingItsArchivedCategoryIsAllowed()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var hiburan = await seed.Client.CategoryIdAsync("Hiburan");
        var id = await seed.Client.AddEntryAsync("2026-12-10", 20_000, hiburan);
        await seed.Client.PostAsync($"/api/daily/categories/{hiburan}/archive");

        await (await seed.Client.PostEntryAsync("2026-12-10", 1_000, hiburan)).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "DAILY_CATEGORY_ARCHIVED");
        var makan = await seed.Client.CategoryIdAsync("Makan");
        await seed.Client.PostAsync($"/api/daily/categories/{makan}/archive");
        await (await seed.Client.PutAsync($"/api/daily/entries/{id}", new { tanggal = "2026-12-10", nominal = 1_000, categoryId = makan })).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "DAILY_CATEGORY_ARCHIVED");

        var keep = await seed.Client.PutAsync($"/api/daily/entries/{id}", new { tanggal = "2026-12-10", nominal = 25_000, categoryId = hiburan });
        keep.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task InvalidBody_400_TanggalOutsideMonthBounds_400_UnknownCategory_404()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var makan = await seed.Client.CategoryIdAsync("Makan");

        await (await seed.Client.PostEntryAsync("2090-01-01", 1_000, makan)).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await (await seed.Client.PostEntryAsync("2010-01-01", 1_000, makan)).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await (await seed.Client.PostEntryAsync("2026-12-10", 0, makan)).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await (await seed.Client.PostEntryAsync("2026-12-10", 1_000_000_000_001, makan)).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await (await seed.Client.PostEntryAsync("2026-12-10", 1_000, makan, new string('x', 201))).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await (await seed.Client.PostEntryAsync("2026-12-10", 1_000, Guid.NewGuid())).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        (await seed.Client.PostAsync("/api/daily/entries", new { tanggal = "10-12-2026", nominal = 1, categoryId = makan })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task NoCandidatePlatform_422_DAILY_PLATFORM_NOT_SET()
    {
        var client = await _factory.LoggedInClientAsync();
        await client.CreatePlatformAsync("Paylater A", "cicilan_utang");
        var makan = await client.CategoryIdAsync("Makan");

        var response = await client.PostEntryAsync("2026-12-10", 1_000, makan);

        await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "DAILY_PLATFORM_NOT_SET");
        (await response.ReadJsonAsync()).GetProperty("kind").GetString().Should().Be("expense");
    }

    [Fact]
    public async Task PostWithoutOrigin_403()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var makan = await seed.Client.CategoryIdAsync("Makan");
        var noOrigin = new TestClient(_factory.CreateRawClient()) { Token = seed.Client.Token };

        await (await noOrigin.PostEntryAsync("2026-12-10", 1_000, makan)).AssertProblemAsync(HttpStatusCode.Forbidden, "CSRF_REJECTED");
    }

    [Fact]
    public async Task List_GroupsByDayDescending_TotalsPerKind_FiltersAndExcludesPlainTransactions()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var client = seed.Client;
        var makan = await client.CategoryIdAsync("Makan");
        var transport = await client.CategoryIdAsync("Transport");
        var pemasukan = await client.CategoryIdAsync("Pemasukan", "income");
        await client.AddEntryAsync("2026-12-10", 45_000, makan, "Siang");
        await client.AddEntryAsync("2026-12-10", 15_000, transport);
        await client.AddEntryAsync("2026-12-10", 100_000, pemasukan);
        await client.AddEntryAsync("2026-12-03", 20_000, makan);
        await client.AddEntryAsync("2027-01-02", 7_000, makan);
        await client.PostTransactionAsync(seed.PlatformIds["Biaya hidup"], "2026-12-05", 99_000);

        var body = await (await client.GetAsync("/api/daily/entries?bulan=2026-12")).ReadJsonAsync();

        body.GetProperty("truncated").GetBoolean().Should().BeFalse();
        var days = body.GetProperty("days").EnumerateArray().ToList();
        days.Select(d => d.GetProperty("tanggal").GetString()).Should().Equal("2026-12-10", "2026-12-03");
        days[0].GetProperty("expense").GetInt64().Should().Be(60_000);
        days[0].GetProperty("income").GetInt64().Should().Be(100_000);
        days[0].GetProperty("entries").GetArrayLength().Should().Be(3);
        days[0].GetProperty("entries")[0].GetProperty("categoryName").GetString().Should().Be("Pemasukan");

        var filtered = await (await client.GetAsync($"/api/daily/entries?bulan=2026-12&kind=expense&categoryId={makan}")).ReadJsonAsync();
        filtered.GetProperty("days").EnumerateArray().Sum(d => d.GetProperty("entries").GetArrayLength()).Should().Be(2);
        await (await client.GetAsync("/api/daily/entries")).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Delete_204_RemovesRealisasi_AndPlainTransactionIsNotADailyEntry_404()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var id = await seed.Client.AddEntryAsync("2026-12-10", 45_000, await seed.Client.CategoryIdAsync("Makan"));
        var plain = await (await seed.Client.PostTransactionAsync(seed.PlatformIds["Biaya hidup"], "2026-12-05", 10_000)).ReadJsonAsync();
        var plainId = plain.GetProperty("transaction").GetProperty("id").GetGuid();

        (await seed.Client.DeleteAsync($"/api/daily/entries/{id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await seed.Client.RealisasiAsync("Biaya hidup", "2026-12")).Should().Be(10_000);
        await (await seed.Client.DeleteAsync($"/api/daily/entries/{id}")).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await seed.Client.DeleteAsync($"/api/daily/entries/{plainId}")).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await seed.Client.PutAsync($"/api/daily/entries/{plainId}", new { tanggal = "2026-12-05", nominal = 1, categoryId = await seed.Client.CategoryIdAsync("Makan") }))
            .AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }
}
