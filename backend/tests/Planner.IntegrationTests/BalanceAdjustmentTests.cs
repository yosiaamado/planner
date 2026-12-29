using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Domain.LivingCost;

namespace Planner.IntegrationTests;

public sealed class BalanceAdjustmentTests : IClassFixture<ApiFixture>
{
    private static readonly DateTimeOffset Today = new(2026, 12, 27, 9, 0, 0, TimeSpan.FromHours(7));
    private readonly ApiFactory _factory;

    public BalanceAdjustmentTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(Today);
    }

    private sealed record Seeded(TestClient Client, Guid Gaji, Guid BiayaHidup);

    private async Task<Seeded> SeedAsync()
    {
        _factory.Clock.Set(Today);
        var client = await _factory.LoggedInClientAsync();
        (await client.PutAsync("/api/settings", new
        {
            saldoAwal = 5_000_000, tanggalSaldoAwal = "2026-11-30", bulanMulaiRencana = "2026-11", gajiDefault = 0,
            tanggalBatasGaji = 25, targetTabunganPerBulan = 0, bufferMinimum = 0,
        })).StatusCode.Should().Be(HttpStatusCode.OK);
        var gaji = await client.CreatePlatformAsync("Gaji", "pemasukan");
        var biaya = await client.CreatePlatformAsync("Biaya hidup", "pengeluaran_rutin");
        await client.PutCellAsync(gaji, "2027-01", 8_000_000);
        await client.PutCellAsync(biaya, "2027-01", 1_200_000);
        (await client.PostTransactionAsync(gaji, "2026-12-01", 8_000_000)).StatusCode.Should().Be(HttpStatusCode.Created);
        (await client.PostTransactionAsync(biaya, "2026-12-10", 1_200_000)).StatusCode.Should().Be(HttpStatusCode.Created);
        (await client.PostTransactionAsync(biaya, "2026-12-26", 300_000)).StatusCode.Should().Be(HttpStatusCode.Created);
        return new Seeded(client, gaji, biaya);
    }

    private static Task<HttpResponseMessage> CreateAsync(TestClient client, string tanggal, long saldoNyata, string? catatan = null) =>
        client.PostAsync("/api/balance-adjustments", new { tanggal, saldoNyata, catatan });

    private static async Task<long> SaldoSekarangAsync(TestClient client) =>
        (await (await client.GetAsync("/api/dashboard")).ReadJsonAsync()).GetProperty("saldoSekarang").GetInt64();

    private static async Task<Dictionary<string, long>> DashboardProyeksiAsync(TestClient client) =>
        (await (await client.GetAsync("/api/dashboard")).ReadJsonAsync()).GetProperty("proyeksi").EnumerateArray()
            .ToDictionary(p => p.GetProperty("bulan").GetString()!, p => p.GetProperty("saldo").GetInt64());

    private static async Task<Dictionary<string, JsonElement>> SummaryRowsAsync(TestClient client, string mode) =>
        (await (await client.GetAsync($"/api/summary?mode={mode}")).ReadJsonAsync()).GetProperty("rows").EnumerateArray()
            .ToDictionary(r => r.GetProperty("bulan").GetString()!);

    private static async Task<Dictionary<string, long>> SimulationBaselineAsync(TestClient client)
    {
        var response = await client.PostAsync(
            "/api/simulations/run", new { scenarios = new[] { new { excludeLoanIds = Array.Empty<Guid>(), includeLoanIds = Array.Empty<Guid>(), loans = Array.Empty<object>() } } });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.ReadJsonAsync()).GetProperty("results")[0].GetProperty("months").EnumerateArray()
            .ToDictionary(m => m.GetProperty("bulan").GetString()!, m => m.GetProperty("saldo").GetInt64());
    }

    private static async Task<Dictionary<string, JsonElement>> PlanSummaryAsync(TestClient client) =>
        (await (await client.GetAsync("/api/plans/grid?from=2026-12&to=2027-03")).ReadJsonAsync()).GetProperty("summary").EnumerateArray()
            .ToDictionary(r => r.GetProperty("bulan").GetString()!);

    [Fact]
    public async Task PlanGrid_FollowsRealBalanceAfterAdjustment_AndRevertsOnDelete()
    {
        var (client, _, _) = await SeedAsync();
        var before = await PlanSummaryAsync(client);
        before["2027-01"].GetProperty("penyesuaian").GetInt64().Should().Be(0);

        var created = await CreateAsync(client, "2026-12-27", 9_000_000);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = (await created.ReadJsonAsync()).GetProperty("id").GetGuid();

        var after = await PlanSummaryAsync(client);
        var proyeksi = await DashboardProyeksiAsync(client);
        after["2026-12"].GetProperty("saldo").GetInt64().Should().Be(before["2026-12"].GetProperty("saldo").GetInt64());
        foreach (var bulan in new[] { "2027-01", "2027-02", "2027-03" })
        {
            after[bulan].GetProperty("saldo").GetInt64().Should().Be(proyeksi[bulan]);
            after[bulan].GetProperty("sisa").GetInt64().Should().Be(before[bulan].GetProperty("sisa").GetInt64());
        }

        // Real 9.000.000 plus January's plan: 8.000.000 in, 1.200.000 out of which 300.000 was already spent on 26 December.
        after["2027-01"].GetProperty("saldo").GetInt64().Should().Be(16_100_000);
        after["2027-01"].GetProperty("penyesuaian").GetInt64().Should().Be(
            16_100_000 - before["2027-01"].GetProperty("saldo").GetInt64());

        (await client.DeleteAsync($"/api/balance-adjustments/{id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await PlanSummaryAsync(client))["2027-01"].GetProperty("saldo").GetInt64()
            .Should().Be(before["2027-01"].GetProperty("saldo").GetInt64());
    }

    [Theory]
    [InlineData("2026-12-24", 25, "2026-12")]
    [InlineData("2026-12-25", 25, "2027-01")]
    [InlineData("2026-12-31", 25, "2027-01")]
    [InlineData("2026-12-01", 1, "2027-01")]
    [InlineData("2026-11-30", 28, "2026-12")]
    public void BudgetMonth_ForBalanceAdjustment(string tanggal, int batas, string expected) =>
        PaydayPeriod.MonthOf(DateOnly.Parse(tanggal), batas).ToString().Should().Be(expected);

    [Fact]
    public async Task Preview_ReturnsTercatatSelisihAndBudgetMonth()
    {
        var s = await SeedAsync();

        var response = await s.Client.GetAsync("/api/balance-adjustments/preview?tanggal=2026-12-24&saldoNyata=11550000");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync();
        body.GetProperty("saldoTercatat").GetInt64().Should().Be(11_800_000);
        body.GetProperty("saldoNyata").GetInt64().Should().Be(11_550_000);
        body.GetProperty("selisih").GetInt64().Should().Be(-250_000);
        body.GetProperty("bulanAnggaran").GetString().Should().Be("2026-12");
        body.GetProperty("tanggalTerakhir").ValueKind.Should().Be(JsonValueKind.Null);

        var without = await (await s.Client.GetAsync("/api/balance-adjustments/preview?tanggal=2026-12-24")).ReadJsonAsync();
        without.GetProperty("saldoNyata").ValueKind.Should().Be(JsonValueKind.Null);
        without.GetProperty("selisih").ValueKind.Should().Be(JsonValueKind.Null);
        (await (await s.Client.GetAsync("/api/balance-adjustments")).ReadJsonAsync()).GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Preview_InvalidInput_Returns400()
    {
        var s = await SeedAsync();

        foreach (var url in new[]
                 {
                     "/api/balance-adjustments/preview",
                     "/api/balance-adjustments/preview?tanggal=besok",
                     "/api/balance-adjustments/preview?tanggal=2026-12-28",
                 })
        {
            var response = await s.Client.GetAsync(url);
            await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
            (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("tanggal", out _).Should().BeTrue();
        }

        var saldo = await s.Client.GetAsync("/api/balance-adjustments/preview?tanggal=2026-12-24&saldoNyata=1000000000001");
        await saldo.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await saldo.ReadJsonAsync()).GetProperty("errors").TryGetProperty("saldoNyata", out _).Should().BeTrue();

        await (await s.Client.GetAsync("/api/balance-adjustments/preview?tanggal=2026-11-30"))
            .AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "BALANCE_ADJUSTMENT_BEFORE_START");
    }

    [Fact]
    public async Task Preview_TercatatEqualsDashboardSaldoSekarangForToday()
    {
        var s = await SeedAsync();

        var preview = await (await s.Client.GetAsync("/api/balance-adjustments/preview?tanggal=2026-12-27")).ReadJsonAsync();

        preview.GetProperty("saldoTercatat").GetInt64().Should().Be(11_500_000);
        (await SaldoSekarangAsync(s.Client)).Should().Be(11_500_000);
    }

    [Fact]
    public async Task Create_StoresSnapshotAndFixedSelisih()
    {
        var s = await SeedAsync();

        var response = await CreateAsync(s.Client, "2026-12-24", 11_550_000, "  Cek ATM  ");

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.ReadJsonAsync();
        var id = body.GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().Should().Contain(id.ToString());
        body.GetProperty("saldoTercatat").GetInt64().Should().Be(11_800_000);
        body.GetProperty("selisih").GetInt64().Should().Be(-250_000);
        body.GetProperty("catatan").GetString().Should().Be("Cek ATM");
        body.GetProperty("tercatatSaatIni").GetInt64().Should().Be(11_800_000);
        body.GetProperty("perluDitinjau").GetBoolean().Should().BeFalse();
        var row = (await _factory.QueryAsync(
            "select saldo_nyata, saldo_tercatat, selisih, catatan, bulan_anggaran::text as bulan from balance_adjustments where id = @i", ("i", id))).Single();
        row["saldo_nyata"].Should().Be(11_550_000L);
        row["saldo_tercatat"].Should().Be(11_800_000L);
        row["selisih"].Should().Be(-250_000L);
        row["catatan"].Should().Be("Cek ATM");
        row["bulan"].Should().Be("2026-12-01");
    }

    [Fact]
    public async Task Create_ShiftsSaldoSekarangByExactlySelisih()
    {
        var s = await SeedAsync();
        (await SaldoSekarangAsync(s.Client)).Should().Be(11_500_000);

        (await CreateAsync(s.Client, "2026-12-24", 11_550_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        (await SaldoSekarangAsync(s.Client)).Should().Be(11_250_000);
    }

    [Fact]
    public async Task Create_ShiftsSummaryDashboardAndSimulasiProjectionByExactlySelisih()
    {
        var s = await SeedAsync();
        var dashBefore = await DashboardProyeksiAsync(s.Client);
        var proyeksiBefore = await SummaryRowsAsync(s.Client, "proyeksi");
        var realisasiBefore = await SummaryRowsAsync(s.Client, "realisasi");
        var rencanaBefore = await SummaryRowsAsync(s.Client, "rencana");
        var simBefore = await SimulationBaselineAsync(s.Client);

        (await CreateAsync(s.Client, "2026-12-24", 11_550_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        var dashAfter = await DashboardProyeksiAsync(s.Client);
        dashAfter.Keys.Should().BeEquivalentTo(dashBefore.Keys);
        foreach (var (bulan, saldo) in dashBefore)
        {
            dashAfter[bulan].Should().Be(saldo - 250_000, bulan);
        }

        var simAfter = await SimulationBaselineAsync(s.Client);
        simBefore.Should().NotBeEmpty();
        foreach (var (bulan, saldo) in simBefore)
        {
            simAfter[bulan].Should().Be(saldo - 250_000, bulan);
        }

        foreach (var (mode, before) in new[] { ("proyeksi", proyeksiBefore), ("realisasi", realisasiBefore) })
        {
            var after = await SummaryRowsAsync(s.Client, mode);
            foreach (var (bulan, row) in before)
            {
                var shifted = string.CompareOrdinal(bulan, "2026-12") >= 0;
                after[bulan].GetProperty("saldo").GetInt64().Should().Be(row.GetProperty("saldo").GetInt64() - (shifted ? 250_000 : 0), $"{mode} {bulan}");
                after[bulan].GetProperty("masuk").GetInt64().Should().Be(row.GetProperty("masuk").GetInt64());
                after[bulan].GetProperty("keluar").GetInt64().Should().Be(row.GetProperty("keluar").GetInt64());
            }

            after["2026-12"].GetProperty("penyesuaian").GetInt64().Should().Be(-250_000);
            after["2026-11"].GetProperty("penyesuaian").GetInt64().Should().Be(0);
            after["2026-11"].GetProperty("saldo").GetInt64().Should().Be(before["2026-11"].GetProperty("saldo").GetInt64());
        }

        var rencanaAfter = await SummaryRowsAsync(s.Client, "rencana");
        foreach (var (bulan, row) in rencanaBefore)
        {
            rencanaAfter[bulan].GetProperty("saldo").GetInt64().Should().Be(row.GetProperty("saldo").GetInt64());
            rencanaAfter[bulan].GetProperty("sisa").GetInt64().Should().Be(row.GetProperty("sisa").GetInt64());
            rencanaAfter[bulan].GetProperty("penyesuaian").GetInt64().Should().Be(0);
        }
    }

    [Fact]
    public async Task Create_BudgetMonthAroundBatasGaji()
    {
        var s = await SeedAsync();

        var first = await (await CreateAsync(s.Client, "2026-12-24", 11_800_000)).ReadJsonAsync();
        var second = await (await CreateAsync(s.Client, "2026-12-25", 11_800_000)).ReadJsonAsync();

        first.GetProperty("bulanAnggaran").GetString().Should().Be("2026-12");
        second.GetProperty("bulanAnggaran").GetString().Should().Be("2027-01");
    }

    [Fact]
    public async Task Create_SecondAdjustmentSameDate_IncludesFirstInTercatat()
    {
        var s = await SeedAsync();
        (await CreateAsync(s.Client, "2026-12-24", 11_550_000)).StatusCode.Should().Be(HttpStatusCode.Created);
        _factory.Clock.Advance(TimeSpan.FromMinutes(1));

        var preview = await (await s.Client.GetAsync("/api/balance-adjustments/preview?tanggal=2026-12-24&saldoNyata=11550000")).ReadJsonAsync();
        var second = await CreateAsync(s.Client, "2026-12-24", 11_550_000);

        preview.GetProperty("saldoTercatat").GetInt64().Should().Be(11_550_000);
        preview.GetProperty("selisih").GetInt64().Should().Be(0);
        preview.GetProperty("tanggalTerakhir").GetString().Should().Be("2026-12-24");
        second.StatusCode.Should().Be(HttpStatusCode.Created);
        (await second.ReadJsonAsync()).GetProperty("selisih").GetInt64().Should().Be(0);
        (await SaldoSekarangAsync(s.Client)).Should().Be(11_250_000);
    }

    [Fact]
    public async Task Create_BeforeLatestAdjustment_Returns409()
    {
        var s = await SeedAsync();
        (await CreateAsync(s.Client, "2026-12-24", 11_550_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        var response = await CreateAsync(s.Client, "2026-12-20", 5_000_000);

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "BALANCE_ADJUSTMENT_OUT_OF_ORDER");
        (await response.ReadJsonAsync()).GetProperty("tanggalTerakhir").GetString().Should().Be("2026-12-24");
        await (await s.Client.GetAsync("/api/balance-adjustments/preview?tanggal=2026-12-20"))
            .AssertProblemAsync(HttpStatusCode.Conflict, "BALANCE_ADJUSTMENT_OUT_OF_ORDER");
    }

    [Fact]
    public async Task Create_OnTanggalSaldoAwal_Returns422()
    {
        var s = await SeedAsync();

        var response = await CreateAsync(s.Client, "2026-11-30", 5_000_000);

        await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "BALANCE_ADJUSTMENT_BEFORE_START");
        (await response.ReadJsonAsync()).GetProperty("tanggalSaldoAwal").GetString().Should().Be("2026-11-30");
    }

    [Fact]
    public async Task Create_FutureDate_Returns400()
    {
        var s = await SeedAsync();

        var response = await CreateAsync(s.Client, "2026-12-28", 5_000_000);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").GetProperty("tanggal")[0].GetString().Should().Be("Tanggal tidak boleh di masa depan.");
    }

    [Fact]
    public async Task Create_InvalidBody_Returns400()
    {
        var s = await SeedAsync();

        var missing = await s.Client.PostAsync("/api/balance-adjustments", new { tanggal = "2026-12-24", saldoNyata = (long?)null });
        var tooBig = await CreateAsync(s.Client, "2026-12-24", 1_000_000_000_001);
        var longNote = await CreateAsync(s.Client, "2026-12-24", 1, new string('a', 201));
        var noDate = await s.Client.PostAsync("/api/balance-adjustments", new { saldoNyata = 1 });

        await missing.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await missing.ReadJsonAsync()).GetProperty("errors").TryGetProperty("saldoNyata", out _).Should().BeTrue();
        await tooBig.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await tooBig.ReadJsonAsync()).GetProperty("errors").TryGetProperty("saldoNyata", out _).Should().BeTrue();
        await longNote.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await longNote.ReadJsonAsync()).GetProperty("errors").TryGetProperty("catatan", out _).Should().BeTrue();
        await noDate.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await noDate.ReadJsonAsync()).GetProperty("errors").TryGetProperty("tanggal", out _).Should().BeTrue();
        (await _factory.QueryAsync("select count(*) as n from balance_adjustments where user_id = @u", ("u", await s.Client.UserIdAsync()))).Single()["n"].Should().Be(0L);
    }

    [Fact]
    public async Task Create_ZeroSelisih_IsAllowed()
    {
        var s = await SeedAsync();

        var response = await CreateAsync(s.Client, "2026-12-24", 11_800_000);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await response.ReadJsonAsync()).GetProperty("selisih").GetInt64().Should().Be(0);
        var dashboard = await (await s.Client.GetAsync("/api/dashboard")).ReadJsonAsync();
        dashboard.GetProperty("penyesuaianTerakhir").GetString().Should().Be("2026-12-24");
        dashboard.GetProperty("tanggalBatasGaji").GetInt32().Should().Be(25);
    }

    [Fact]
    public async Task Create_NegativeSaldoNyata_IsAllowed()
    {
        var s = await SeedAsync();

        var response = await CreateAsync(s.Client, "2026-12-24", -100_000);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await response.ReadJsonAsync()).GetProperty("selisih").GetInt64().Should().Be(-11_900_000);
    }

    [Fact]
    public async Task Dashboard_WithoutAdjustment_HasNullPenyesuaianTerakhir()
    {
        var s = await SeedAsync();

        var dashboard = await (await s.Client.GetAsync("/api/dashboard")).ReadJsonAsync();

        dashboard.GetProperty("penyesuaianTerakhir").ValueKind.Should().Be(JsonValueKind.Null);
        dashboard.GetProperty("tanggalBatasGaji").GetInt32().Should().Be(25);
    }

    [Fact]
    public async Task Delete_RestoresProjectionAndSaldoSekarang()
    {
        var s = await SeedAsync();
        var dashBefore = await DashboardProyeksiAsync(s.Client);
        var summaryBefore = await SummaryRowsAsync(s.Client, "proyeksi");
        var id = (await (await CreateAsync(s.Client, "2026-12-24", 11_550_000)).ReadJsonAsync()).GetProperty("id").GetGuid();

        var response = await s.Client.DeleteAsync($"/api/balance-adjustments/{id}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await SaldoSekarangAsync(s.Client)).Should().Be(11_500_000);
        (await DashboardProyeksiAsync(s.Client)).Should().BeEquivalentTo(dashBefore);
        var summaryAfter = await SummaryRowsAsync(s.Client, "proyeksi");
        summaryAfter.Keys.Should().BeEquivalentTo(summaryBefore.Keys);
        foreach (var (bulan, row) in summaryBefore)
        {
            summaryAfter[bulan].GetProperty("saldo").GetInt64().Should().Be(row.GetProperty("saldo").GetInt64());
            summaryAfter[bulan].GetProperty("penyesuaian").GetInt64().Should().Be(0);
        }

        (await (await s.Client.GetAsync("/api/dashboard")).ReadJsonAsync()).GetProperty("penyesuaianTerakhir").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task List_BackdatedTransaction_FlagsPerluDitinjau()
    {
        var s = await SeedAsync();
        (await CreateAsync(s.Client, "2026-12-24", 11_550_000)).StatusCode.Should().Be(HttpStatusCode.Created);
        var before = (await (await s.Client.GetAsync("/api/balance-adjustments")).ReadJsonAsync())[0];
        before.GetProperty("perluDitinjau").GetBoolean().Should().BeFalse();

        (await s.Client.PostTransactionAsync(s.BiayaHidup, "2026-12-15", 100_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        var item = (await (await s.Client.GetAsync("/api/balance-adjustments")).ReadJsonAsync())[0];
        item.GetProperty("tercatatSaatIni").GetInt64().Should().Be(11_700_000);
        item.GetProperty("perluDitinjau").GetBoolean().Should().BeTrue();
        item.GetProperty("selisih").GetInt64().Should().Be(-250_000);
        item.GetProperty("saldoTercatat").GetInt64().Should().Be(11_800_000);
    }

    [Fact]
    public async Task List_SecondSameDateAdjustment_IsNotFlaggedAndOlderDeleteFlagsNewer()
    {
        var s = await SeedAsync();
        var first = (await (await CreateAsync(s.Client, "2026-12-24", 11_550_000)).ReadJsonAsync()).GetProperty("id").GetGuid();
        _factory.Clock.Advance(TimeSpan.FromMinutes(1));
        (await CreateAsync(s.Client, "2026-12-24", 11_000_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        (await (await s.Client.GetAsync("/api/balance-adjustments")).ReadJsonAsync()).EnumerateArray()
            .Should().OnlyContain(i => !i.GetProperty("perluDitinjau").GetBoolean());

        (await s.Client.DeleteAsync($"/api/balance-adjustments/{first}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var items = (await (await s.Client.GetAsync("/api/balance-adjustments")).ReadJsonAsync()).EnumerateArray().ToList();
        items.Should().ContainSingle().Which.GetProperty("perluDitinjau").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task List_OrderedNewestFirst()
    {
        var s = await SeedAsync();
        await CreateAsync(s.Client, "2026-12-24", 11_550_000);
        await CreateAsync(s.Client, "2026-12-26", 11_000_000);

        var items = (await (await s.Client.GetAsync("/api/balance-adjustments")).ReadJsonAsync()).EnumerateArray()
            .Select(i => i.GetProperty("tanggal").GetString()).ToList();

        items.Should().Equal("2026-12-26", "2026-12-24");
    }

    [Fact]
    public async Task UserB_CannotListOrDeleteUserA_Adjustment()
    {
        var a = await SeedAsync();
        var baselineSaldo = (await SummaryRowsAsync(a.Client, "proyeksi"))["2026-12"].GetProperty("saldo").GetInt64();
        var id = (await (await CreateAsync(a.Client, "2026-12-24", 11_550_000)).ReadJsonAsync()).GetProperty("id").GetGuid();
        var b = await SeedAsync();

        (await (await b.Client.GetAsync("/api/balance-adjustments")).ReadJsonAsync()).GetArrayLength().Should().Be(0);
        (await b.Client.DeleteAsync($"/api/balance-adjustments/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SaldoSekarangAsync(b.Client)).Should().Be(11_500_000);
        (await (await b.Client.GetAsync("/api/dashboard")).ReadJsonAsync()).GetProperty("penyesuaianTerakhir").ValueKind.Should().Be(JsonValueKind.Null);
        var previewB = await (await b.Client.GetAsync("/api/balance-adjustments/preview?tanggal=2026-12-24")).ReadJsonAsync();
        previewB.GetProperty("tanggalTerakhir").ValueKind.Should().Be(JsonValueKind.Null);
        previewB.GetProperty("saldoTercatat").GetInt64().Should().Be(11_800_000);
        var summaryB = await SummaryRowsAsync(b.Client, "proyeksi");
        summaryB.Values.Should().OnlyContain(r => r.GetProperty("penyesuaian").GetInt64() == 0);
        summaryB["2026-12"].GetProperty("saldo").GetInt64().Should().Be(baselineSaldo);
        (await SaldoSekarangAsync(a.Client)).Should().Be(11_250_000);
        (await (await a.Client.GetAsync("/api/balance-adjustments")).ReadJsonAsync()).GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task Delete_Unknown_Returns404()
    {
        var s = await SeedAsync();

        await (await s.Client.DeleteAsync($"/api/balance-adjustments/{Guid.NewGuid()}")).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Create_BeyondLimit_Returns422()
    {
        var s = await SeedAsync();
        var userId = await s.Client.UserIdAsync();
        await _factory.WithDbAsync(userId, async db =>
        {
            for (var i = 0; i < 500; i++)
            {
                db.BalanceAdjustments.Add(new BalanceAdjustment
                {
                    UserId = userId, Tanggal = new DateOnly(2026, 12, 1), BulanAnggaran = new YearMonth(2026, 12),
                    SaldoNyata = 1, SaldoTercatat = 1, Selisih = 0, CreatedAt = Today.AddSeconds(i),
                });
            }

            await db.SaveChangesAsync();
            return 0;
        });

        var response = await CreateAsync(s.Client, "2026-12-24", 11_550_000);

        await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "BALANCE_ADJUSTMENT_LIMIT");
        (await response.ReadJsonAsync()).GetProperty("detail").GetString().Should().Be("Batas 500 penyesuaian tercapai. Hapus yang lama dulu.");
        (await (await s.Client.GetAsync("/api/balance-adjustments")).ReadJsonAsync()).GetArrayLength().Should().Be(500);
    }

    [Fact]
    public async Task List_AdjustmentsAcrossDates_ComputeTercatatSaatIniCumulatively()
    {
        var s = await SeedAsync();
        (await CreateAsync(s.Client, "2026-12-10", 6_000_000)).StatusCode.Should().Be(HttpStatusCode.Created);
        _factory.Clock.Advance(TimeSpan.FromMinutes(1));
        (await CreateAsync(s.Client, "2026-12-24", 11_000_000)).StatusCode.Should().Be(HttpStatusCode.Created);
        _factory.Clock.Advance(TimeSpan.FromMinutes(1));
        (await CreateAsync(s.Client, "2026-12-27", 10_000_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        var items = (await (await s.Client.GetAsync("/api/balance-adjustments")).ReadJsonAsync()).EnumerateArray().ToList();

        items.Select(i => i.GetProperty("perluDitinjau").GetBoolean()).Should().AllBeEquivalentTo(false);
        items.Select(i => i.GetProperty("tercatatSaatIni").GetInt64()).Should().Equal(i0(items));
        static long[] i0(List<JsonElement> list) => list.Select(i => i.GetProperty("saldoTercatat").GetInt64()).ToArray();
    }

    [Fact]
    public async Task Unauthenticated_Returns401()
    {
        var anonymous = _factory.CreateClient();

        await (await anonymous.GetAsync("/api/balance-adjustments")).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        await (await anonymous.GetAsync("/api/balance-adjustments/preview?tanggal=2026-12-24")).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }

    [Fact]
    public async Task Post_WithoutOrigin_Returns403()
    {
        var s = await SeedAsync();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/balance-adjustments")
        {
            Content = JsonContent.Create(new { tanggal = "2026-12-24", saldoNyata = 11_550_000 }),
        };
        request.Headers.Add("Cookie", $"{TestClient.CookieName}={s.Client.Token}");
        request.Headers.Add("X-Real-IP", ApiFactory.NextIp());

        var response = await _factory.CreateRawClient().SendAsync(request);

        await response.AssertProblemAsync(HttpStatusCode.Forbidden, "CSRF_REJECTED");
        (await _factory.QueryAsync("select count(*) as n from balance_adjustments where user_id = @u", ("u", await s.Client.UserIdAsync()))).Single()["n"].Should().Be(0L);
    }
}
