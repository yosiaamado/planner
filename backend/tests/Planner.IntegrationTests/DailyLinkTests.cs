using System.Net;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.IntegrationTests;

public sealed class DailyLinkTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public DailyLinkTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(DailyTestData.Dec10);
    }

    private static async Task<List<Guid>> PlatformsOfMonthAsync(TestClient client, string bulan) =>
        (await (await client.GetAsync($"/api/transactions?bulan={bulan}")).ReadJsonAsync()).GetProperty("items").EnumerateArray()
            .Select(t => t.GetProperty("platformId").GetGuid()).ToList();

    [Fact]
    public async Task Get_ShowsAutoPickedAsNotPersisted()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var body = await (await seed.Client.GetAsync("/api/daily/links")).ReadJsonAsync();

        body.GetProperty("expense").GetProperty("platformId").GetGuid().Should().Be(seed.PlatformIds["Biaya hidup"]);
        body.GetProperty("expense").GetProperty("persisted").GetBoolean().Should().BeFalse();
        body.GetProperty("income").GetProperty("name").GetString().Should().Be("Pemasukan lain");
    }

    [Fact]
    public async Task ChangeExpenseLink_MovesAllEntries_RealisasiFollows()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var client = seed.Client;
        var makan = await client.CategoryIdAsync("Makan");
        await client.AddEntryAsync("2026-11-20", 30_000, makan);
        await client.AddEntryAsync("2026-12-10", 45_000, makan);
        await client.AddEntryAsync("2026-12-08", 150_000, await client.CategoryIdAsync("Pemasukan", "income"));
        (await client.PostTransactionAsync(seed.PlatformIds["Biaya hidup"], "2026-12-05", 9_000)).EnsureSuccessStatusCode();

        var response = await client.PutLinksAsync(seed.PlatformIds["Kebutuhan khusus"], seed.PlatformIds["Pemasukan lain"]);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync();
        body.GetProperty("movedEntries").GetProperty("expense").GetInt32().Should().Be(2);
        body.GetProperty("movedEntries").GetProperty("income").GetInt32().Should().Be(0);
        body.GetProperty("links").GetProperty("expense").GetProperty("name").GetString().Should().Be("Kebutuhan khusus");
        body.GetProperty("links").GetProperty("expense").GetProperty("persisted").GetBoolean().Should().BeTrue();
        (await client.RealisasiAsync("Biaya hidup", "2026-12")).Should().Be(9_000);
        (await PlatformsOfMonthAsync(client, "2026-11")).Should().Equal(seed.PlatformIds["Kebutuhan khusus"]);
        (await client.RealisasiAsync("Kebutuhan khusus", "2026-12")).Should().Be(45_000);
        (await client.RealisasiAsync("Pemasukan lain", "2026-12")).Should().Be(150_000);
        var links = await (await client.GetAsync("/api/daily/links")).ReadJsonAsync();
        links.GetProperty("expense").GetProperty("platformId").GetGuid().Should().Be(seed.PlatformIds["Kebutuhan khusus"]);
        (await client.OverviewAsync()).GetProperty("spent").GetInt64().Should().Be(45_000);

        var bills = await (await client.GetAsync("/api/bills?bulan=2026-12")).ReadJsonAsync();
        var billNames = bills.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("platformName").GetString()).ToList();
        billNames.Should().Contain("Biaya hidup").And.NotContain("Kebutuhan khusus");
        var grid = await (await client.GetAsync("/api/plans/grid?from=2026-12&to=2026-12")).ReadJsonAsync();
        var markers = grid.GetProperty("groups").EnumerateArray().SelectMany(g => g.GetProperty("platforms").EnumerateArray())
            .ToDictionary(p => p.GetProperty("name").GetString()!, p => p.GetProperty("dailyLink").GetString());
        markers["Kebutuhan khusus"].Should().Be("expense");
        markers["Biaya hidup"].Should().BeNull();
        markers["Pemasukan lain"].Should().Be("income");
    }

    [Fact]
    public async Task MarkLunasThenLink_CurrentMonthProyeksiUsesMaxOfRealisasiAndRencana()
    {
        var marked = await LinkedWithBudgetAndSpendAsync(markLunasFirst: true);
        var control = await LinkedWithBudgetAndSpendAsync(markLunasFirst: false);

        marked.Should().Be(control);
    }

    private async Task<long> LinkedWithBudgetAndSpendAsync(bool markLunasFirst)
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var dec = YearMonth.Parse("2026-12");
        var jajan = await seed.AddPlatformAsync(_factory, "Jajan", Jenis.PengeluaranRutin);
        await seed.SetPlanAsync(_factory, "Jajan", dec, 1_000_000);
        await seed.AddTransactionAsync(_factory, "Jajan", new DateOnly(2026, 12, 3), dec, 200_000);
        if (markLunasFirst)
        {
            await seed.MarkPaidAsync(_factory, "Jajan", dec);
        }

        (await seed.Client.PutLinksAsync(jajan, seed.PlatformIds["Pemasukan lain"])).EnsureSuccessStatusCode();
        return await ProyeksiKeluarAsync(seed.Client);
    }

    private static async Task<long> ProyeksiKeluarAsync(TestClient client)
    {
        var grid = await (await client.GetAsync("/api/plans/grid?from=2026-12&to=2026-12")).ReadJsonAsync();
        return grid.GetProperty("summary")[0].GetProperty("keluar").GetInt64();
    }

    [Fact]
    public async Task ChangeIncomeLink_MovesIncomeEntriesOnly_AndNewEntriesFollowTheLink()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var client = seed.Client;
        await client.AddEntryAsync("2026-12-08", 150_000, await client.CategoryIdAsync("Pemasukan", "income"));
        await client.AddEntryAsync("2026-12-09", 10_000, await client.CategoryIdAsync("Makan"));

        var body = await (await client.PutLinksAsync(seed.PlatformIds["Biaya hidup"], seed.PlatformIds["THR"])).ReadJsonAsync();

        body.GetProperty("movedEntries").GetProperty("income").GetInt32().Should().Be(1);
        body.GetProperty("movedEntries").GetProperty("expense").GetInt32().Should().Be(0);
        (await client.RealisasiAsync("THR", "2026-12")).Should().Be(150_000);
        (await client.RealisasiAsync("Biaya hidup", "2026-12")).Should().Be(10_000);
        await client.AddEntryAsync("2026-12-10", 5_000, await client.CategoryIdAsync("Pemasukan", "income"));
        (await client.RealisasiAsync("THR", "2026-12")).Should().Be(155_000);
    }

    [Fact]
    public async Task WrongJenis_422_ArchivedPlatform_422_Unknown_404_Missing_400()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var client = seed.Client;

        await (await client.PutLinksAsync(seed.PlatformIds["Gaji"], seed.PlatformIds["Pemasukan lain"])).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "PLATFORM_JENIS_MISMATCH");
        await (await client.PutLinksAsync(seed.PlatformIds["Biaya hidup"], seed.PlatformIds["Kos"])).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "PLATFORM_JENIS_MISMATCH");
        await seed.ArchiveAsync(_factory, "Kos");
        await (await client.PutLinksAsync(seed.PlatformIds["Kos"], seed.PlatformIds["Pemasukan lain"])).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "PLATFORM_ARCHIVED");
        await (await client.PutLinksAsync(Guid.NewGuid(), seed.PlatformIds["Pemasukan lain"])).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await client.PutAsync("/api/daily/links", new { expensePlatformId = seed.PlatformIds["Biaya hidup"] })).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await client.PutLinksAsync(seed.PlatformIds["Gaji"], seed.PlatformIds["Pemasukan lain"])).StatusCode.Should().NotBe(HttpStatusCode.OK);
        (await client.PutLinksAsync(seed.PlatformIds["Biaya hidup"], seed.PlatformIds["Gaji"])).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
