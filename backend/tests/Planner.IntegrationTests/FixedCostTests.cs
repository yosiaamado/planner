using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Planner.Domain.Common;
using Planner.Infrastructure.Persistence;
using Planner.Infrastructure.Persistence.Migrations;

namespace Planner.IntegrationTests;

public sealed class FixedCostTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public FixedCostTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private static async Task<JsonElement> ItemAsync(TestClient client, string name) =>
        (await (await client.GetAsync("/api/fixed-costs")).ReadJsonAsync()).GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("name").GetString() == name);

    private static async Task<long> PlannedAsync(TestClient client, Guid id, string month)
    {
        var grid = await (await client.GetAsync($"/api/plans/grid?from={month}&to={month}")).ReadJsonAsync();
        var row = grid.GetProperty("groups").EnumerateArray().Single(g => g.GetProperty("jenis").GetString() == "biaya_tetap")
            .GetProperty("platforms").EnumerateArray().Single(p => p.GetProperty("platformId").GetGuid() == id);
        return row.GetProperty("cells").TryGetProperty(month, out var cell) ? cell.GetProperty("nominal").GetInt64() : 0;
    }

    private static async Task<Guid> CreateAsync(TestClient client, string name, long nominal, string mulai)
    {
        var response = await client.PostAsync("/api/fixed-costs", new { name, nominal, mulai });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.ReadJsonAsync()).GetProperty("platformId").GetGuid();
    }

    [Fact]
    public async Task Create_FillsEveryLaterMonth_AndCountsAsSpending()
    {
        var client = await _factory.LoggedInClientAsync();
        var id = await CreateAsync(client, "Internet", 350_000, "2027-01");

        (await PlannedAsync(client, id, "2026-12")).Should().Be(0);
        (await PlannedAsync(client, id, "2027-01")).Should().Be(350_000);
        (await PlannedAsync(client, id, "2036-06")).Should().Be(350_000);

        var item = await ItemAsync(client, "Internet");
        item.GetProperty("nominal").GetInt64().Should().Be(0);
        item.GetProperty("berikutnya").GetProperty("bulan").GetString().Should().Be("2027-01");

        var grid = await (await client.GetAsync("/api/plans/grid?from=2027-01&to=2027-01")).ReadJsonAsync();
        var summary = grid.GetProperty("summary")[0];
        summary.GetProperty("keluar").GetInt64().Should().Be(350_000);
        summary.GetProperty("byJenis").GetProperty("biaya_tetap").GetInt64().Should().Be(350_000);
    }

    [Fact]
    public async Task Create_KeepsThePlatformDetails()
    {
        var client = await _factory.LoggedInClientAsync();
        var body = new { name = "Internet", nominal = 350_000, mulai = "2026-12", aliases = new[] { "Wifi" }, warna = "#112233", catatan = "Rumah" };
        (await client.PostAsync("/api/fixed-costs", body)).StatusCode.Should().Be(HttpStatusCode.Created);
        await (await client.PostAsync("/api/fixed-costs", new { name = "X", nominal = 5, mulai = "2026-12", warna = "merah" })).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");

        var platforms = await (await client.GetAsync("/api/platforms")).ReadJsonAsync();
        var saved = platforms.EnumerateArray().Single(p => p.GetProperty("name").GetString() == "Internet");
        saved.GetProperty("jenis").GetString().Should().Be("biaya_tetap");
        saved.GetProperty("aliases")[0].GetString().Should().Be("Wifi");
        saved.GetProperty("warna").GetString().Should().Be("#112233");
        saved.GetProperty("catatan").GetString().Should().Be("Rumah");
    }

    [Fact]
    public async Task Update_ChangesFromTheChosenMonthOnly_ZeroStopsIt()
    {
        var client = await _factory.LoggedInClientAsync();
        var id = await CreateAsync(client, "Internet", 350_000, "2026-12");

        (await client.PutAsync($"/api/fixed-costs/{id}", new { name = "Internet", nominal = 400_000, mulai = "2027-03" })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await PlannedAsync(client, id, "2027-02")).Should().Be(350_000);
        (await PlannedAsync(client, id, "2027-03")).Should().Be(400_000);
        var raised = await ItemAsync(client, "Internet");
        raised.GetProperty("nominal").GetInt64().Should().Be(350_000);
        raised.GetProperty("berikutnya").GetProperty("nominal").GetInt64().Should().Be(400_000);
        raised.GetProperty("berikutnya").GetProperty("bulan").GetString().Should().Be("2027-03");

        await client.PutAsync($"/api/fixed-costs/{id}", new { name = "Internet", nominal = 0, mulai = "2027-05" });
        (await PlannedAsync(client, id, "2027-04")).Should().Be(400_000);
        (await PlannedAsync(client, id, "2027-05")).Should().Be(0);
    }

    [Fact]
    public async Task Rename_KeepsEditedMonths()
    {
        var client = await _factory.LoggedInClientAsync();
        var id = await CreateAsync(client, "Internet", 350_000, "2026-12");
        await client.PutCellAsync(id, "2027-02", 500_000);

        await client.PutAsync($"/api/fixed-costs/{id}", new { name = "Wifi", tanggalJatuhTempo = 5 });

        (await PlannedAsync(client, id, "2027-02")).Should().Be(500_000);
        var item = await ItemAsync(client, "Wifi");
        item.GetProperty("tanggalJatuhTempo").GetInt32().Should().Be(5);
        item.GetProperty("berikutnya").ValueKind.Should().Be(JsonValueKind.Null, "a single edited month is not a new amount");
    }

    [Fact]
    public async Task Invalid_Or_Foreign_IsRejected_AndLeavesNothingBehind()
    {
        var owner = await _factory.LoggedInClientAsync();
        var other = await _factory.LoggedInClientAsync();
        var id = await CreateAsync(owner, "Internet", 350_000, "2026-12");
        var rutin = await owner.CreatePlatformAsync("Jajan", "pengeluaran_rutin");

        await (await owner.PostAsync("/api/fixed-costs", new { name = "X", nominal = 0, mulai = "2026-12" })).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await (await owner.PostAsync("/api/fixed-costs", new { name = "X", nominal = 5, mulai = "2207-01" })).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await (await owner.PutAsync($"/api/fixed-costs/{id}", new { name = "Internet", nominal = 5 })).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await (await owner.PutAsync($"/api/fixed-costs/{id}", new { name = "Internet", mulai = "2026-12" })).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await (await other.PutAsync($"/api/fixed-costs/{id}", new { name = "Internet" })).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await owner.PutAsync($"/api/fixed-costs/{rutin}", new { name = "Jajan" })).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");

        var platforms = await (await owner.GetAsync("/api/platforms")).ReadJsonAsync();
        platforms.EnumerateArray().Select(p => p.GetProperty("name").GetString()).Should().NotContain("X");
    }

    [Fact]
    public async Task Migration_MovesKos_ButNotTheDailyBudgetPlatform()
    {
        var client = await _factory.LoggedInClientAsync();
        var linkedClient = await _factory.LoggedInClientAsync();
        var kos = await client.CreatePlatformAsync("Kos", "pengeluaran_rutin");
        var makan = await client.CreatePlatformAsync("Makan", "pengeluaran_rutin");
        var linked = await linkedClient.CreatePlatformAsync("Kos", "pengeluaran_rutin");
        var income = await linkedClient.CreatePlatformAsync("Gaji", "pemasukan");
        (await linkedClient.PutLinksAsync(linked, income)).StatusCode.Should().Be(HttpStatusCode.OK);
        await client.PutCellAsync(kos, "2027-01", 2_000_000);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync(BiayaTetap.KosToBiayaTetapSql);

        var jenis = await db.Platforms.IgnoreQueryFilters().Where(p => p.Id == kos || p.Id == makan || p.Id == linked)
            .ToDictionaryAsync(p => p.Id, p => p.Jenis);
        jenis[kos].Should().Be(Jenis.BiayaTetap);
        jenis[makan].Should().Be(Jenis.PengeluaranRutin);
        jenis[linked].Should().Be(Jenis.PengeluaranRutin);
        (await PlannedAsync(client, kos, "2027-01")).Should().Be(2_000_000);
    }
}
