using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Planner.IntegrationTests;

public sealed class SavingsTests : IClassFixture<ApiFixture>
{
    private static readonly DateTimeOffset Today = new(2026, 12, 10, 9, 0, 0, TimeSpan.FromHours(7));
    private readonly ApiFactory _factory;

    public SavingsTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(Today);
    }

    private async Task<TestClient> SeedAsync(long saldoAwalTabungan = 0)
    {
        _factory.Clock.Set(Today);
        var client = await _factory.LoggedInClientAsync();
        (await client.PutAsync("/api/settings", new
        {
            saldoAwal = 5_000_000,
            tanggalSaldoAwal = "2026-11-30",
            bulanMulaiRencana = "2026-11",
            gajiDefault = 0,
            tanggalBatasGaji = 25,
            targetTabunganPerBulan = 0,
            bufferMinimum = 0,
            saldoAwalTabungan,
        })).StatusCode.Should().Be(HttpStatusCode.OK);
        return client;
    }

    private static Task<HttpResponseMessage> EntryAsync(TestClient client, string tanggal, string tipe, long nominal, string? keterangan = null) =>
        client.PostAsync("/api/savings/entries", new { tanggal, tipe, nominal, keterangan });

    private static async Task<JsonElement> LedgerAsync(TestClient client) => await (await client.GetAsync("/api/savings")).ReadJsonAsync();

    private static async Task<JsonElement?> TabunganCellAsync(TestClient client, string bulan)
    {
        var grid = await (await client.GetAsync("/api/plans/grid?from=2026-12&to=2027-02")).ReadJsonAsync();
        return grid.GetProperty("tabungan").GetProperty("status").TryGetProperty(bulan, out var cell) ? cell.Clone() : null;
    }

    [Fact]
    public async Task CreateSetor_RunningBalance()
    {
        var client = await SeedAsync(1_000_000);

        var response = await EntryAsync(client, "2026-12-05", "setor", 500_000, "Gaji");

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.ReadJsonAsync();
        body.GetProperty("saldoSetelah").GetInt64().Should().Be(1_500_000);
        body.GetProperty("bulanAnggaran").GetString().Should().Be("2026-12");
        body.GetProperty("tipe").GetString().Should().Be("setor");
        var ledger = await LedgerAsync(client);
        ledger.GetProperty("saldo").GetInt64().Should().Be(1_500_000);
        ledger.GetProperty("saldoAwal").GetInt64().Should().Be(1_000_000);
        ledger.GetProperty("entries").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task Tarik_ExceedingBalance_Returns422()
    {
        var client = await SeedAsync(1_000_000);
        await EntryAsync(client, "2026-12-05", "setor", 500_000);

        var response = await EntryAsync(client, "2026-12-06", "tarik", 1_600_000);

        await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "SAVINGS_INSUFFICIENT");
        var body = await response.ReadJsonAsync();
        body.GetProperty("saldoTersedia").GetInt64().Should().Be(1_500_000);
        body.GetProperty("detail").GetString().Should().Be("Saldo tabungan tidak cukup. Maksimal penarikan pada tanggal ini Rp1.500.000.");
        (await EntryAsync(client, "2026-12-06", "tarik", 1_500_000)).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task BackdatedTarik_MakingLaterBalanceNegative_Returns422()
    {
        var client = await SeedAsync();
        await EntryAsync(client, "2026-12-05", "setor", 1_000_000);
        await EntryAsync(client, "2026-12-08", "tarik", 1_000_000);

        var response = await EntryAsync(client, "2026-12-06", "tarik", 100_000);

        await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "SAVINGS_INSUFFICIENT");
        (await response.ReadJsonAsync()).GetProperty("saldoTersedia").GetInt64().Should().Be(0);
        (await LedgerAsync(client)).GetProperty("entries").GetArrayLength().Should().Be(2);
    }

    [Fact]
    public async Task DeleteSetor_WouldGoNegative_Returns409()
    {
        var client = await SeedAsync();
        var setor = await (await EntryAsync(client, "2026-12-05", "setor", 1_000_000)).ReadJsonAsync();
        await EntryAsync(client, "2026-12-08", "tarik", 1_000_000);

        var response = await client.DeleteAsync($"/api/savings/entries/{setor.GetProperty("id").GetGuid()}");

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "SAVINGS_BALANCE_NEGATIVE");
        var body = await response.ReadJsonAsync();
        body.GetProperty("tanggal").GetString().Should().Be("2026-12-08");
        body.GetProperty("detail").GetString().Should().Be("Tidak bisa dihapus: saldo tabungan akan minus pada 8 Des 2026.");
        (await LedgerAsync(client)).GetProperty("entries").GetArrayLength().Should().Be(2);
    }

    [Fact]
    public async Task Delete_UnknownEntry_Returns404()
    {
        var client = await SeedAsync();

        await (await client.DeleteAsync($"/api/savings/entries/{Guid.NewGuid()}")).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task FutureTanggal_Returns400()
    {
        var client = await SeedAsync();

        var response = await EntryAsync(client, "2026-12-11", "setor", 1000);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").GetProperty("tanggal")[0].GetString()
            .Should().Be("Tanggal tidak boleh di masa depan.");
    }

    [Fact]
    public async Task CreateEntry_InvalidBody_Returns400()
    {
        var client = await SeedAsync();

        var response = await client.PostAsync("/api/savings/entries", new { tanggal = "2026-12-05", nominal = 0, keterangan = new string('a', 201) });

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        errors.GetProperty("tipe")[0].GetString().Should().Be("Jenis wajib dipilih.");
        errors.GetProperty("nominal")[0].GetString().Should().Be("Nominal harus antara 1 dan 1.000.000.000.000.");
        errors.GetProperty("keterangan")[0].GetString().Should().Be("Keterangan maksimal 200 karakter.");
    }

    [Fact]
    public async Task RecordedBalance_ExcludesSavings()
    {
        var client = await SeedAsync();
        var before = await (await client.GetAsync("/api/balance-adjustments/preview?tanggal=2026-12-10")).ReadJsonAsync();

        await EntryAsync(client, "2026-12-05", "setor", 500_000);
        var after = await (await client.GetAsync("/api/balance-adjustments/preview?tanggal=2026-12-10")).ReadJsonAsync();

        (before.GetProperty("saldoTercatat").GetInt64() - after.GetProperty("saldoTercatat").GetInt64()).Should().Be(500_000);
    }

    [Fact]
    public async Task SavingsPlan_PutZero_DeletesRow()
    {
        var client = await SeedAsync();
        (await client.PutAsync("/api/savings/plan", new { bulan = "2027-01", nominal = 1_000_000 })).StatusCode.Should().Be(HttpStatusCode.OK);
        var grid = await (await client.GetAsync("/api/plans/grid?from=2026-12&to=2027-02")).ReadJsonAsync();
        grid.GetProperty("tabungan").GetProperty("total").GetInt64().Should().Be(1_000_000);

        var cleared = await client.PutAsync("/api/savings/plan", new { bulan = "2027-01", nominal = 0 });

        cleared.StatusCode.Should().Be(HttpStatusCode.OK);
        grid = await (await client.GetAsync("/api/plans/grid?from=2026-12&to=2027-02")).ReadJsonAsync();
        grid.GetProperty("tabungan").GetProperty("cells").EnumerateObject().Should().BeEmpty();
        var invalid = await client.PutAsync("/api/savings/plan", new { nominal = -1 });
        await invalid.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task SavingsPlan_Fill()
    {
        var client = await SeedAsync();
        await client.PutAsync("/api/savings/plan", new { bulan = "2027-01", nominal = 250_000 });

        var response = await client.PostAsync("/api/savings/plan/fill", new { from = "2026-12", to = "2027-11", nominal = 1_000_000, onlyEmpty = true });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync();
        body.GetProperty("updated").GetInt32().Should().Be(11);
        body.GetProperty("skipped").GetInt32().Should().Be(1);
        var all = await client.PostAsync("/api/savings/plan/fill", new { from = "2026-12", to = "2027-11", nominal = 1_000_000, onlyEmpty = false });
        (await all.ReadJsonAsync()).GetProperty("updated").GetInt32().Should().Be(12);
    }

    [Fact]
    public async Task SavingsPlanCheck_CreatesSetorForRemainder()
    {
        var client = await SeedAsync();
        await client.PutAsync("/api/savings/plan", new { bulan = "2026-12", nominal = 1_000_000 });
        await EntryAsync(client, "2026-12-03", "setor", 300_000);

        var response = await client.PostAsync("/api/savings/plan-checks", new { bulan = "2026-12" });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.ReadJsonAsync();
        body.GetProperty("status").GetString().Should().Be("lunas");
        body.GetProperty("check").GetProperty("autoNominal").GetInt64().Should().Be(700_000);
        var ledger = await LedgerAsync(client);
        var auto = ledger.GetProperty("entries").EnumerateArray().Single(e => e.GetProperty("dariRencana").GetBoolean());
        auto.GetProperty("nominal").GetInt64().Should().Be(700_000);
        auto.GetProperty("keterangan").GetString().Should().Be("Setoran rencana");
        await (await client.PostAsync("/api/savings/plan-checks", new { bulan = "2026-12" }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "PLAN_ALREADY_CHECKED");

        (await client.DeleteAsync("/api/savings/plan-checks?bulan=2026-12")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await LedgerAsync(client)).GetProperty("saldo").GetInt64().Should().Be(300_000);
        (await TabunganCellAsync(client, "2026-12"))!.Value.GetProperty("checked").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task SavingsPlanCheck_Errors()
    {
        var client = await SeedAsync();
        await client.PutAsync("/api/savings/plan", new { bulan = "2027-01", nominal = 1_000_000 });

        await (await client.PostAsync("/api/savings/plan-checks", new { bulan = "2027-01" }))
            .AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "ADJUSTMENT_FUTURE_MONTH");
        await (await client.PostAsync("/api/savings/plan-checks", new { bulan = "2026-12" }))
            .AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "NO_PLAN");
        await (await client.DeleteAsync("/api/savings/plan-checks?bulan=2026-12")).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await client.DeleteAsync("/api/savings/plan-checks")).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task SavingsPlanCheck_NextMonth_OpensOnPayday_DatedToday()
    {
        var client = await SeedAsync();
        await client.PutAsync("/api/savings/plan", new { bulan = "2027-01", nominal = 1_000_000 });
        (await TabunganCellAsync(client, "2027-01")).Should().BeNull();

        _factory.Clock.Set(new DateTimeOffset(2026, 12, 28, 9, 0, 0, TimeSpan.FromHours(7)));
        (await TabunganCellAsync(client, "2027-01"))!.Value.GetProperty("checkable").GetBoolean().Should().BeTrue();
        (await client.PostAsync("/api/savings/plan-checks", new { bulan = "2027-01" })).StatusCode.Should().Be(HttpStatusCode.Created);

        var entry = (await LedgerAsync(client)).GetProperty("entries").EnumerateArray().Should().ContainSingle().Subject;
        entry.GetProperty("tanggal").GetString().Should().Be("2026-12-28");
        entry.GetProperty("bulanAnggaran").GetString().Should().Be("2027-01");
    }

    [Fact]
    public async Task SavingsPlanCheck_UncheckWouldGoNegative_Returns409()
    {
        var client = await SeedAsync();
        await client.PutAsync("/api/savings/plan", new { bulan = "2026-12", nominal = 1_000_000 });
        await client.PostAsync("/api/savings/plan-checks", new { bulan = "2026-12" });
        (await EntryAsync(client, "2026-12-10", "tarik", 1_000_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        var response = await client.DeleteAsync("/api/savings/plan-checks?bulan=2026-12");

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "SAVINGS_BALANCE_NEGATIVE");
        (await TabunganCellAsync(client, "2026-12"))!.Value.GetProperty("checked").GetBoolean().Should().BeTrue();
        (await LedgerAsync(client)).GetProperty("entries").GetArrayLength().Should().Be(2);
    }

    [Fact]
    public async Task DeleteLinkedEntry_RemovesCheck()
    {
        var client = await SeedAsync();
        await client.PutAsync("/api/savings/plan", new { bulan = "2026-12", nominal = 1_000_000 });
        var created = await (await client.PostAsync("/api/savings/plan-checks", new { bulan = "2026-12" })).ReadJsonAsync();
        var entryId = created.GetProperty("check").GetProperty("autoId").GetGuid();

        (await client.DeleteAsync($"/api/savings/entries/{entryId}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var cell = (await TabunganCellAsync(client, "2026-12"))!.Value;
        cell.GetProperty("checked").GetBoolean().Should().BeFalse();
        cell.GetProperty("status").GetString().Should().Be("belum");
    }

    [Fact]
    public async Task Summary_IncludesSavingsFields()
    {
        var client = await SeedAsync(1_000_000);
        await EntryAsync(client, "2026-12-05", "setor", 400_000);

        var rows = (await (await client.GetAsync("/api/summary?mode=realisasi")).ReadJsonAsync()).GetProperty("rows").EnumerateArray()
            .ToDictionary(r => r.GetProperty("bulan").GetString()!);

        var december = rows["2026-12"];
        december.GetProperty("mutasiTabungan").GetInt64().Should().Be(400_000);
        december.GetProperty("tabungan").GetInt64().Should().Be(1_400_000);
        december.GetProperty("totalAset").GetInt64().Should().Be(december.GetProperty("saldo").GetInt64() + 1_400_000);
    }

    [Fact]
    public async Task Entries_AreOrderedNewestFirstWithRunningBalance()
    {
        var client = await SeedAsync();
        await EntryAsync(client, "2026-12-02", "setor", 1_000_000);
        await EntryAsync(client, "2026-12-04", "tarik", 250_000);

        var entries = (await LedgerAsync(client)).GetProperty("entries").EnumerateArray().ToList();

        entries.Select(e => e.GetProperty("saldoSetelah").GetInt64()).Should().Equal(750_000, 1_000_000);
    }

    [Fact]
    public async Task ConcurrentTarik_NeverOverdrawsBalance()
    {
        var client = await SeedAsync();
        await EntryAsync(client, "2026-12-05", "setor", 1_000_000);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => EntryAsync(client, "2026-12-06", "tarik", 1_000_000)));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity).Should().Be(5);
        (await LedgerAsync(client)).GetProperty("saldo").GetInt64().Should().Be(0);
    }
}
