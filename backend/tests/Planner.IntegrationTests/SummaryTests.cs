using System.Net;
using System.Text.Json;
using Planner.Domain.Common;

using Planner.TestSupport;

namespace Planner.IntegrationTests;

public sealed class SummaryTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public SummaryTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    [Fact]
    public async Task Rencana_AfterSeed_MatchesExpectedTable()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var body = await (await seed.Client.GetAsync("/api/summary?mode=rencana")).ReadJsonAsync();

        body.GetProperty("mode").GetString().Should().Be("rencana");
        body.GetProperty("currentMonth").GetString().Should().Be("2026-12");
        body.GetProperty("rangeStart").GetString().Should().Be("2026-12");
        body.GetProperty("rangeEnd").GetString().Should().Be("2027-12");
        body.GetProperty("bufferMinimum").GetInt64().Should().Be(ExampleData.Buffer);
        var rows = body.GetProperty("rows").EnumerateArray().ToList();
        rows.Should().HaveCount(ExampleData.Rencana.Count);
        for (var i = 0; i < ExampleData.Rencana.Count; i++)
        {
            var e = ExampleData.Rencana[i];
            rows[i].GetProperty("bulan").GetString().Should().Be(e.Bulan);
            rows[i].GetProperty("masuk").GetInt64().Should().Be(e.Masuk);
            rows[i].GetProperty("keluar").GetInt64().Should().Be(e.Keluar);
            rows[i].GetProperty("sisa").GetInt64().Should().Be(e.Sisa);
            rows[i].GetProperty("saldo").GetInt64().Should().Be(e.Saldo);
            rows[i].GetProperty("tabunganAmanKumulatif").GetInt64().Should().Be(e.Aman);
            rows[i].GetProperty("sisaCicilanKeDepan").GetInt64().Should().Be(e.SisaCicilanKeDepan);
        }

        rows[1].GetProperty("status").GetString().Should().Be("minus");
        rows[0].GetProperty("byJenis").GetProperty("cicilan_utang").GetInt64().Should().Be(ExampleData.Dec2026.CicilanUtang);
        rows[0].GetProperty("byJenis").GetProperty("pemasukan_tambahan").GetInt64().Should().Be(ExampleData.Dec2026.PemasukanTambahan);
        rows[0].GetProperty("sisaCicilanKeDepan").GetInt64().Should().Be(ExampleData.Dec2026.SisaCicilanKeDepan);
    }

    [Fact]
    public async Task Proyeksi_Default_EqualsRencanaWithoutTransactions()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var proyeksi = await (await seed.Client.GetAsync("/api/summary")).ReadJsonAsync();
        var rencana = await (await seed.Client.GetAsync("/api/summary?mode=rencana")).ReadJsonAsync();

        proyeksi.GetProperty("mode").GetString().Should().Be("proyeksi");
        proyeksi.GetProperty("rows").EnumerateArray().Select(r => r.GetProperty("saldo").GetInt64())
            .Should().Equal(rencana.GetProperty("rows").EnumerateArray().Select(r => r.GetProperty("saldo").GetInt64()));
    }

    [Fact]
    public async Task Akulaku_F3AC()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        await seed.AddPlatformAsync(_factory, "Akulaku", Jenis.CicilanUtang);
        await seed.SetPlanAsync(_factory, "Akulaku", new YearMonth(2027, 3), 500_000);

        var rows = (await (await seed.Client.GetAsync("/api/summary?mode=rencana")).ReadJsonAsync()).GetProperty("rows");

        var mar = rows.EnumerateArray().Single(r => r.GetProperty("bulan").GetString() == "2027-03");
        mar.GetProperty("keluar").GetInt64().Should().Be(ExampleData.Row("2027-03").Keluar + 500_000);
        mar.GetProperty("saldo").GetInt64().Should().Be(ExampleData.Row("2027-03").Saldo - 500_000);
        rows.EnumerateArray().Single(r => r.GetProperty("bulan").GetString() == "2027-02").GetProperty("saldo").GetInt64().Should().Be(ExampleData.Feb2027.Saldo);
    }

    [Fact]
    public async Task ArchivedPlatformStillCounted()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        await seed.ArchiveAsync(_factory, "Kartu Kredit B");

        var rows = (await (await seed.Client.GetAsync("/api/summary?mode=rencana")).ReadJsonAsync()).GetProperty("rows");

        rows[0].GetProperty("keluar").GetInt64().Should().Be(ExampleData.Dec2026.Keluar);
        rows[0].GetProperty("byJenis").GetProperty("cicilan_utang").GetInt64().Should().Be(ExampleData.Dec2026.CicilanUtang);
    }

    [Fact]
    public async Task SelisihRealisasiRencana_ForCurrentMonth_NullForFuture()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        await seed.AddTransactionAsync(_factory, "Paylater A", new DateOnly(2026, 12, 1), new YearMonth(2026, 12), 2_000_000);

        var rows = (await (await seed.Client.GetAsync("/api/summary?mode=rencana")).ReadJsonAsync()).GetProperty("rows");

        var selisih = rows[0].GetProperty("selisihRealisasiRencana");
        selisih.GetProperty("masuk").GetInt64().Should().Be(-ExampleData.Dec2026.Masuk);
        selisih.GetProperty("keluar").GetInt64().Should().Be(2_000_000 - ExampleData.Dec2026.Keluar);
        selisih.GetProperty("sisa").GetInt64().Should().Be(-2_000_000 - ExampleData.Dec2026.Sisa);
        rows[1].GetProperty("selisihRealisasiRencana").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Range_FromBeforeStart_IsClampedAndToSlices()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var body = await (await seed.Client.GetAsync("/api/summary?mode=rencana&from=2026-01&to=2027-02")).ReadJsonAsync();

        body.GetProperty("rangeStart").GetString().Should().Be("2026-12");
        body.GetProperty("rangeEnd").GetString().Should().Be("2027-02");
        body.GetProperty("rows").GetArrayLength().Should().Be(3);
    }

    [Theory]
    [InlineData("mode=bogus", "mode")]
    [InlineData("from=2027-13", "from")]
    [InlineData("from=2027-05&to=2027-01", "from")]
    [InlineData("to=2200-01", "to")]
    public async Task InvalidQuery_400WithFieldError(string query, string field)
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var response = await seed.Client.GetAsync($"/api/summary?{query}");

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty(field, out _).Should().BeTrue();
    }

    [Fact]
    public async Task Platforms_ShowsRencanaRealisasiSelisih()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var body = await (await seed.Client.GetAsync("/api/summary/platforms?from=2026-12&to=2027-01")).ReadJsonAsync();

        var paylater = body.EnumerateArray().Single(p => p.GetProperty("name").GetString() == "Paylater A");
        var dec = paylater.GetProperty("months").GetProperty("2026-12");
        dec.GetProperty("rencana").GetInt64().Should().Be(2_450_000);
        dec.GetProperty("realisasi").GetInt64().Should().Be(0);
        dec.GetProperty("selisih").GetInt64().Should().Be(-2_450_000);
        paylater.GetProperty("months").EnumerateObject().Should().HaveCount(2);
        body.EnumerateArray().Select(p => p.GetProperty("name").GetString()).Should().NotContain("Pinjol J");
    }

    [Fact]
    public async Task Summary_OtherUsersData_NotVisible()
    {
        await BudgetSeedData.CreateAsync(_factory);
        var other = await _factory.LoggedInClientAsync();

        var rows = (await (await other.GetAsync("/api/summary?mode=rencana")).ReadJsonAsync()).GetProperty("rows");

        rows.EnumerateArray().Should().OnlyContain(r => r.GetProperty("masuk").GetInt64() == 0 && r.GetProperty("keluar").GetInt64() == 0);
        (await (await other.GetAsync("/api/summary/platforms")).ReadJsonAsync()).GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Unauthenticated_401()
    {
        var response = await _factory.CreateClient().GetAsync("/api/summary");

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }

    [Fact]
    public async Task Platforms_DailyLinkMarker()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        static Dictionary<string, string?> Markers(JsonElement body) => body.EnumerateArray()
            .ToDictionary(p => p.GetProperty("name").GetString()!, p => p.GetProperty("dailyLink").GetString());

        await _factory.SetLinksAsync(seed.UserId, null, null);
        var before = Markers(await (await seed.Client.GetAsync("/api/summary/platforms?from=2026-12&to=2026-12")).ReadJsonAsync());
        await _factory.SetLinksAsync(seed.UserId, seed.PlatformIds["Biaya hidup"], seed.PlatformIds["Pemasukan lain"]);
        var after = Markers(await (await seed.Client.GetAsync("/api/summary/platforms?from=2026-12&to=2026-12")).ReadJsonAsync());

        before.Values.Should().OnlyContain(v => v == null);
        after["Biaya hidup"].Should().Be("expense");
        after["Pemasukan lain"].Should().Be("income");
        after.Where(kv => kv.Key is not ("Biaya hidup" or "Pemasukan lain")).Should().OnlyContain(kv => kv.Value == null);
    }
}
