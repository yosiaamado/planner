using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.IntegrationTests;

public sealed class PlanCheckEdgeTests : IClassFixture<ApiFixture>
{
    private static readonly DateTimeOffset Today = new(2026, 12, 10, 9, 0, 0, TimeSpan.FromHours(7));
    private readonly ApiFactory _factory;

    public PlanCheckEdgeTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(Today);
    }

    private sealed record Seeded(TestClient Client, Guid UserId, Guid Gaji, Guid Kredivo);

    private async Task<Seeded> SeedAsync(DateTimeOffset? now = null)
    {
        _factory.Clock.Set(now ?? Today);
        var client = await _factory.LoggedInClientAsync();
        (await client.PutAsync("/api/settings", new
        {
            saldoAwal = 5_000_000,
            tanggalSaldoAwal = "2026-10-31",
            bulanMulaiRencana = "2026-11",
            gajiDefault = 0,
            tanggalBatasGaji = 25,
            targetTabunganPerBulan = 0,
            bufferMinimum = 0,
        })).StatusCode.Should().Be(HttpStatusCode.OK);
        var gaji = await client.CreatePlatformAsync("Gaji", "pemasukan");
        var kredivo = await client.CreatePlatformAsync("Kredivo", "cicilan_utang");
        return new Seeded(client, await client.UserIdAsync(), gaji, kredivo);
    }

    private static async Task<JsonElement> CellAsync(TestClient client, Guid platformId, string bulan)
    {
        var grid = await (await client.GetAsync("/api/plans/grid?from=2026-11&to=2026-12")).ReadJsonAsync();
        var platform = grid.GetProperty("groups").EnumerateArray().SelectMany(g => g.GetProperty("platforms").EnumerateArray())
            .Single(p => p.GetProperty("platformId").GetGuid() == platformId);
        return platform.GetProperty("status").GetProperty(bulan).Clone();
    }

    private Task<List<Transaction>> TransactionsAsync(Seeded s, Guid platformId) =>
        _factory.WithDbAsync(s.UserId, db => db.Transactions.AsNoTracking().Where(t => t.PlatformId == platformId).ToListAsync());

    private static Task<HttpResponseMessage> PutTransactionAsync(TestClient client, Guid id, Guid platformId, string tanggal, string bulan, long nominal) =>
        client.PutAsync($"/api/transactions/{id}", new { tanggal, bulanAnggaran = bulan, platformId, nominal, keterangan = "Realisasi rencana" });

    [Fact]
    public async Task Check_AlreadyChecked_DoesNotCreateSecondTransaction()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Kredivo, "2026-12", 1_500_000);
        await s.Client.PostAsync("/api/plans/checks", new { platformId = s.Kredivo, bulan = "2026-12" });

        (await s.Client.PostAsync("/api/plans/checks", new { platformId = s.Kredivo, bulan = "2026-12" }))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await TransactionsAsync(s, s.Kredivo)).Should().ContainSingle();
    }

    [Fact]
    public async Task Uncheck_AfterAutoTransactionEdited_DeletesEditedTransactionAndResetsCell()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Kredivo, "2026-12", 1_500_000);
        var created = await (await s.Client.PostAsync("/api/plans/checks", new { platformId = s.Kredivo, bulan = "2026-12" })).ReadJsonAsync();
        var autoId = created.GetProperty("check").GetProperty("autoId").GetGuid();
        (await PutTransactionAsync(s.Client, autoId, s.Kredivo, "2026-12-10", "2026-12", 800_000)).StatusCode.Should().Be(HttpStatusCode.OK);

        var edited = await CellAsync(s.Client, s.Kredivo, "2026-12");
        edited.GetProperty("check").GetProperty("autoNominal").GetInt64().Should().Be(800_000);
        edited.GetProperty("realisasi").GetInt64().Should().Be(800_000);
        edited.GetProperty("status").GetString().Should().Be("lunas");

        (await s.Client.DeleteAsync($"/api/plans/checks?platformId={s.Kredivo}&bulan=2026-12")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await TransactionsAsync(s, s.Kredivo)).Should().BeEmpty();
        var cell = await CellAsync(s.Client, s.Kredivo, "2026-12");
        cell.GetProperty("status").GetString().Should().Be("belum");
        cell.GetProperty("realisasi").GetInt64().Should().Be(0);
        cell.GetProperty("check").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Gaji_AfterSalaryCutoffDay_CheckKeepsBudgetMonthAndRealisasi()
    {
        var s = await SeedAsync(new DateTimeOffset(2026, 12, 27, 9, 0, 0, TimeSpan.FromHours(7)));
        await s.Client.PutCellAsync(s.Gaji, "2026-11", 8_000_000);
        await s.Client.PutCellAsync(s.Gaji, "2026-12", 8_000_000);

        (await s.Client.PostAsync("/api/plans/checks", new { platformId = s.Gaji, bulan = "2026-12" })).StatusCode.Should().Be(HttpStatusCode.Created);
        (await s.Client.PostAsync("/api/plans/checks", new { platformId = s.Gaji, bulan = "2026-11" })).StatusCode.Should().Be(HttpStatusCode.Created);

        var transactions = (await TransactionsAsync(s, s.Gaji)).OrderBy(t => t.Tanggal).ToList();
        transactions.Select(t => (t.Tanggal, t.BulanAnggaran)).Should().Equal(
            (new DateOnly(2026, 10, 25), new YearMonth(2026, 11)),
            (new DateOnly(2026, 11, 25), new YearMonth(2026, 12)));
        (await CellAsync(s.Client, s.Gaji, "2026-11")).GetProperty("realisasi").GetInt64().Should().Be(8_000_000);
        (await CellAsync(s.Client, s.Gaji, "2026-12")).GetProperty("realisasi").GetInt64().Should().Be(8_000_000);
    }

    [Fact]
    public async Task Check_LoanLockedCicilanCell_IsCheckableAndChecks()
    {
        var s = await SeedAsync();
        var cair = await s.Client.CreatePlatformAsync("Cair", "pemasukan_tambahan");
        await _factory.InsertLoanWithPlanItemAsync(s.UserId, cair, s.Kredivo, new YearMonth(2026, 12), 1_000_000);
        (await s.Client.PostTransactionAsync(s.Kredivo, "2026-12-02", 400_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        (await CellAsync(s.Client, s.Kredivo, "2026-12")).GetProperty("checkable").GetBoolean().Should().BeTrue();
        var response = await s.Client.PostAsync("/api/plans/checks", new { platformId = s.Kredivo, bulan = "2026-12" });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await response.ReadJsonAsync()).GetProperty("check").GetProperty("autoNominal").GetInt64().Should().Be(600_000);
        (await TransactionsAsync(s, s.Kredivo)).Sum(t => t.Nominal).Should().Be(1_000_000);
    }


    [Fact]
    public async Task EditAutoTransactionToOtherMonth_CheckedCellKeepsRealisasiConsistent()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Kredivo, "2026-11", 1_000_000);
        await s.Client.PutCellAsync(s.Kredivo, "2026-12", 1_500_000);
        var created = await (await s.Client.PostAsync("/api/plans/checks", new { platformId = s.Kredivo, bulan = "2026-12" })).ReadJsonAsync();
        var autoId = created.GetProperty("check").GetProperty("autoId").GetGuid();

        (await PutTransactionAsync(s.Client, autoId, s.Kredivo, "2026-11-20", "2026-11", 1_500_000)).StatusCode.Should().Be(HttpStatusCode.OK);

        var december = await CellAsync(s.Client, s.Kredivo, "2026-12");
        var rows = (await (await s.Client.GetAsync("/api/summary?mode=proyeksi")).ReadJsonAsync()).GetProperty("rows").EnumerateArray()
            .ToDictionary(r => r.GetProperty("bulan").GetString()!);
        (december.GetProperty("checked").GetBoolean(), december.GetProperty("realisasi").GetInt64(), rows["2026-12"].GetProperty("keluar").GetInt64())
            .Should().Be((false, 0L, 1_500_000L), "the transaction that settled the cell no longer belongs to it");
    }

    [Fact]
    public async Task SavingsPlanCheck_SetorAlreadyCoversPlan_NoEntryCreated()
    {
        var s = await SeedAsync();
        await s.Client.PutAsync("/api/savings/plan", new { bulan = "2026-12", nominal = 1_000_000 });
        await s.Client.PostAsync("/api/savings/entries", new { tanggal = "2026-12-03", tipe = "setor", nominal = 1_200_000 });

        var response = await s.Client.PostAsync("/api/savings/plan-checks", new { bulan = "2026-12" });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.ReadJsonAsync();
        body.GetProperty("check").GetProperty("autoId").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("lebih").GetInt64().Should().Be(200_000);
        (await (await s.Client.GetAsync("/api/savings")).ReadJsonAsync()).GetProperty("entries").GetArrayLength().Should().Be(1);
        (await s.Client.DeleteAsync("/api/savings/plan-checks?bulan=2026-12")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await (await s.Client.GetAsync("/api/savings")).ReadJsonAsync()).GetProperty("saldo").GetInt64().Should().Be(1_200_000);
    }

    [Fact]
    public async Task EditAutoTransactionToOtherPlatform_DropsCheck()
    {
        var s = await SeedAsync();
        var lain = await s.Client.CreatePlatformAsync("Lain", "pengeluaran_rutin");
        await s.Client.PutCellAsync(s.Kredivo, "2026-12", 1_500_000);
        var created = await (await s.Client.PostAsync("/api/plans/checks", new { platformId = s.Kredivo, bulan = "2026-12" })).ReadJsonAsync();
        var autoId = created.GetProperty("check").GetProperty("autoId").GetGuid();

        (await PutTransactionAsync(s.Client, autoId, lain, "2026-12-10", "2026-12", 1_500_000)).StatusCode.Should().Be(HttpStatusCode.OK);

        var cell = await CellAsync(s.Client, s.Kredivo, "2026-12");
        cell.GetProperty("checked").GetBoolean().Should().BeFalse();
        cell.GetProperty("realisasi").GetInt64().Should().Be(0);
        (await s.Client.DeleteAsync($"/api/plans/checks?platformId={s.Kredivo}&bulan=2026-12")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await TransactionsAsync(s, lain)).Should().ContainSingle();
    }

    [Fact]
    public async Task EditAutoTransactionNominalOnly_KeepsCheck()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Kredivo, "2026-12", 1_500_000);
        var created = await (await s.Client.PostAsync("/api/plans/checks", new { platformId = s.Kredivo, bulan = "2026-12" })).ReadJsonAsync();
        var autoId = created.GetProperty("check").GetProperty("autoId").GetGuid();

        (await PutTransactionAsync(s.Client, autoId, s.Kredivo, "2026-12-11", "2026-12", 900_000)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await CellAsync(s.Client, s.Kredivo, "2026-12")).GetProperty("checked").GetBoolean().Should().BeTrue();
    }
}
