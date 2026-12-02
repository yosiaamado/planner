using System.Text.Json;
using System.Net;
using Planner.Application.Transactions;
using Planner.Domain.Common;

namespace Planner.IntegrationTests;

public sealed class TransactionTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public TransactionTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private static async Task<string> BudgetMonthAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.ReadJsonAsync()).GetProperty("transaction").GetProperty("bulanAnggaran").GetString()!;
    }

    [Theory]
    [InlineData("2026-12-28", "2027-01")]
    [InlineData("2026-12-25", "2027-01")]
    [InlineData("2026-12-24", "2026-12")]
    public void BudgetMonthRule_Gaji_UsesCutoffOf25(string tanggal, string expected) =>
        BudgetMonthRule.Default(DateOnly.Parse(tanggal), Jenis.Pemasukan, 25).ToString().Should().Be(expected);

    [Theory]
    [InlineData("2027-02-27", "2027-02")]
    [InlineData("2027-02-28", "2027-03")]
    [InlineData("2027-03-29", "2027-03")]
    [InlineData("2027-03-30", "2027-04")]
    public void BudgetMonthRule_Gaji_ClampsCutoffToShortMonth(string tanggal, string expected) =>
        BudgetMonthRule.Default(DateOnly.Parse(tanggal), Jenis.Pemasukan, 30).ToString().Should().Be(expected);

    [Fact]
    public void BudgetMonthRule_OtherJenisNeverShift() =>
        new[] { Jenis.PemasukanTambahan, Jenis.PengeluaranRutin, Jenis.CicilanUtang }
            .Select(j => BudgetMonthRule.Default(new DateOnly(2026, 12, 31), j, 1).ToString()).Should().AllBe("2026-12");

    [Fact]
    public async Task DefaultBudgetMonth_Gaji28Dec_IsJan2027()
    {
        var client = await _factory.LoggedInClientAsync();
        var gaji = await client.CreatePlatformAsync("Gaji", "pemasukan");

        (await BudgetMonthAsync(await client.PostTransactionAsync(gaji, "2026-12-28", 9_100_000))).Should().Be("2027-01");
    }

    [Fact]
    public async Task DefaultBudgetMonth_Gaji24Dec_IsDec2026()
    {
        var client = await _factory.LoggedInClientAsync();
        var gaji = await client.CreatePlatformAsync("Gaji", "pemasukan");

        (await BudgetMonthAsync(await client.PostTransactionAsync(gaji, "2026-12-24", 9_100_000))).Should().Be("2026-12");
    }

    [Fact]
    public async Task DefaultBudgetMonth_PaylaterA28Dec_IsDec2026()
    {
        var client = await _factory.LoggedInClientAsync();
        var paylater = await client.CreatePlatformAsync("Paylater A", "cicilan_utang");

        (await BudgetMonthAsync(await client.PostTransactionAsync(paylater, "2026-12-28", 1000))).Should().Be("2026-12");
    }

    [Fact]
    public async Task DefaultBudgetMonth_CutoffFromSettings20_Gaji21Dec_IsJan2027()
    {
        var client = await _factory.LoggedInClientAsync();
        await client.PutAsync("/api/settings", new
        {
            saldoAwal = 0, tanggalSaldoAwal = "2026-11-30", bulanMulaiRencana = "2026-12", gajiDefault = 0,
            tanggalBatasGaji = 20, targetTabunganPerBulan = 0, bufferMinimum = 0,
        });
        var gaji = await client.CreatePlatformAsync("Gaji", "pemasukan");

        (await BudgetMonthAsync(await client.PostTransactionAsync(gaji, "2026-12-21", 1000))).Should().Be("2027-01");
        (await BudgetMonthAsync(await client.PostTransactionAsync(gaji, "2026-12-19", 1000))).Should().Be("2026-12");
        (await BudgetMonthAsync(await client.PostTransactionAsync(gaji, "2026-12-21", 1000, bulanAnggaran: "2026-12"))).Should().Be("2026-12");
    }

    [Fact]
    public async Task Create_ReturnsBillForBillPlatform_NullForIncome()
    {
        var client = await _factory.LoggedInClientAsync();
        var paylater = await client.CreatePlatformAsync("Paylater A", "cicilan_utang");
        var gaji = await client.CreatePlatformAsync("Gaji", "pemasukan");
        await client.PutCellAsync(paylater, "2026-12", 2_450_000);

        var bill = await client.PostTransactionAsync(paylater, "2026-12-05", 1_500_000, keterangan: "  cicilan  ");
        var income = await client.PostTransactionAsync(gaji, "2026-12-05", 1_000_000);

        bill.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await bill.ReadJsonAsync();
        body.GetProperty("transaction").GetProperty("keterangan").GetString().Should().Be("cicilan");
        body.GetProperty("transaction").GetProperty("platformName").GetString().Should().Be("Paylater A");
        body.GetProperty("bill").GetProperty("status").GetString().Should().Be("sebagian");
        body.GetProperty("bill").GetProperty("sisa").GetInt64().Should().Be(950_000);
        (await income.ReadJsonAsync()).GetProperty("bill").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1_000_000_000_001)]
    public async Task Nominal_OutOfRange_400(long nominal)
    {
        var client = await _factory.LoggedInClientAsync();
        var kos = await client.CreatePlatformAsync("Kos", "pengeluaran_rutin");

        var response = await client.PostTransactionAsync(kos, "2026-12-01", nominal);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("nominal", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Create_MissingFieldsAndLongKeterangan_400()
    {
        var client = await _factory.LoggedInClientAsync();

        var response = await client.PostAsync("/api/transactions", new { keterangan = new string('x', 201) });

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        foreach (var field in new[] { "tanggal", "platformId", "nominal", "keterangan" })
        {
            errors.TryGetProperty(field, out _).Should().BeTrue(field);
        }
    }

    [Fact]
    public async Task Create_UnknownOrForeignPlatform_404()
    {
        var owner = await _factory.LoggedInClientAsync();
        var other = await _factory.LoggedInClientAsync();
        var foreign = await owner.CreatePlatformAsync("Milik owner", "pengeluaran_rutin");

        await (await other.PostTransactionAsync(foreign, "2026-12-01", 1000)).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        (await other.PostTransactionAsync(Guid.NewGuid(), "2026-12-01", 1000)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task OtherUsersTransaction_Put_404()
    {
        var owner = await _factory.LoggedInClientAsync();
        var attacker = await _factory.LoggedInClientAsync();
        var ownerPlatform = await owner.CreatePlatformAsync("Kos", "pengeluaran_rutin");
        var attackerPlatform = await attacker.CreatePlatformAsync("Kos", "pengeluaran_rutin");
        var id = (await (await owner.PostTransactionAsync(ownerPlatform, "2026-12-01", 1000)).ReadJsonAsync())
            .GetProperty("transaction").GetProperty("id").GetGuid();

        var put = await attacker.PutAsync($"/api/transactions/{id}", new { tanggal = "2026-12-01", platformId = attackerPlatform, nominal = 1, bulanAnggaran = "2026-12" });

        await put.AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        (await attacker.DeleteAsync($"/api/transactions/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await (await attacker.GetAsync("/api/transactions")).ReadJsonAsync()).GetProperty("total").GetInt64().Should().Be(0);
        (await (await owner.GetAsync("/api/transactions")).ReadJsonAsync()).GetProperty("items")[0].GetProperty("nominal").GetInt64().Should().Be(1000);
    }

    [Fact]
    public async Task Put_UpdatesAndRequiresBulanAnggaran_DeleteRestoresBill()
    {
        var client = await _factory.LoggedInClientAsync();
        var paylater = await client.CreatePlatformAsync("Paylater A", "cicilan_utang");
        await client.PutCellAsync(paylater, "2026-12", 2_450_000);
        var created = await (await client.PostTransactionAsync(paylater, "2026-12-05", 1_000_000)).ReadJsonAsync();
        var id = created.GetProperty("transaction").GetProperty("id").GetGuid();

        var missing = await client.PutAsync($"/api/transactions/{id}", new { tanggal = "2026-12-06", platformId = paylater, nominal = 2_450_000 });
        var put = await client.PutAsync($"/api/transactions/{id}", new { tanggal = "2026-12-06", platformId = paylater, nominal = 2_450_000, bulanAnggaran = "2026-12" });

        await missing.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        put.StatusCode.Should().Be(HttpStatusCode.OK);
        (await put.ReadJsonAsync()).GetProperty("bill").GetProperty("status").GetString().Should().Be("lunas");

        (await client.DeleteAsync($"/api/transactions/{id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var bills = await (await client.GetAsync("/api/bills?bulan=2026-12")).ReadJsonAsync();
        bills.GetProperty("items")[0].GetProperty("status").GetString().Should().Be("belum_bayar");
    }

    [Fact]
    public async Task List_FiltersPagesAndOrders()
    {
        var client = await _factory.LoggedInClientAsync();
        var kos = await client.CreatePlatformAsync("Kos", "pengeluaran_rutin");
        var gaji = await client.CreatePlatformAsync("Gaji", "pemasukan");
        await client.PostTransactionAsync(kos, "2026-12-01", 1000, keterangan: "Bayar 100% kos");
        await client.PostTransactionAsync(kos, "2026-12-03", 2000, keterangan: "bayar100x kos");
        await client.PostTransactionAsync(gaji, "2026-12-02", 3000);
        await client.PostTransactionAsync(kos, "2027-01-10", 4000);

        var all = await (await client.GetAsync("/api/transactions")).ReadJsonAsync();
        all.GetProperty("total").GetInt64().Should().Be(4);
        all.GetProperty("page").GetInt32().Should().Be(1);
        all.GetProperty("pageSize").GetInt32().Should().Be(50);
        all.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("tanggal").GetString())
            .Should().Equal("2027-01-10", "2026-12-03", "2026-12-02", "2026-12-01");

        async Task<int> Count(string query) =>
            (await (await client.GetAsync("/api/transactions?" + query)).ReadJsonAsync()).GetProperty("items").GetArrayLength();

        (await Count("bulan=2027-01")).Should().Be(1);
        (await Count($"platformId={gaji}")).Should().Be(1);
        (await Count("jenis=pemasukan")).Should().Be(1);
        (await Count("jenis=pengeluaran_rutin")).Should().Be(3);
        (await Count("q=BAYAR")).Should().Be(2);
        (await Count("q=100%25")).Should().Be(1);
        (await Count("q=_")).Should().Be(0);
        var paged = await (await client.GetAsync("/api/transactions?page=2&pageSize=3")).ReadJsonAsync();
        paged.GetProperty("items").GetArrayLength().Should().Be(1);
        paged.GetProperty("total").GetInt64().Should().Be(4);
    }

    [Theory]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=201")]
    [InlineData("page=0")]
    [InlineData("page=2000000000")]
    [InlineData("jenis=bukan")]
    [InlineData("bulan=2026-13")]
    public async Task List_BadQuery_400(string query)
    {
        var client = await _factory.LoggedInClientAsync();

        await (await client.GetAsync("/api/transactions?" + query)).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Unauthenticated_401()
    {
        await (await _factory.CreateClient().GetAsync("/api/transactions")).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }

    [Theory]
    [InlineData("2207-01-05", null)]
    [InlineData("2026-12-05", "2207-01")]
    public async Task Create_BudgetMonthFarOutsideWindow_400_AndDashboardStaysUp(string tanggal, string? bulan)
    {
        var client = await _factory.LoggedInClientAsync();
        var kos = await client.CreatePlatformAsync("Kos", "pengeluaran_rutin");

        var response = await client.PostTransactionAsync(kos, tanggal, 100_000, bulanAnggaran: bulan);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await client.GetAsync("/api/dashboard")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task PutDailyEntry_409_DeleteDailyEntry_204()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var biaya = seed.PlatformIds["Biaya hidup"];
        var makan = await _factory.AddCategoryAsync(seed.UserId, "Makan");
        var entryId = await _factory.AddEntryAsync(seed.UserId, biaya, makan, "2026-12-10", 45_000, "Makan siang");

        var put = await seed.Client.PutAsync(
            $"/api/transactions/{entryId}", new { tanggal = "2026-12-10", platformId = biaya, nominal = 50_000, bulanAnggaran = "2026-12" });
        var delete = await seed.Client.DeleteAsync($"/api/transactions/{entryId}");

        await put.AssertProblemAsync(HttpStatusCode.Conflict, "DAILY_ENTRY_MANAGED");
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var list = await (await seed.Client.GetAsync("/api/transactions?bulan=2026-12")).ReadJsonAsync();
        list.GetProperty("items").EnumerateArray().Select(t => t.GetProperty("id").GetGuid()).Should().NotContain(entryId);
    }

    [Fact]
    public async Task PutDailyEntry_Rejected_BeforeAnyChange()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var biaya = seed.PlatformIds["Biaya hidup"];
        var makan = await _factory.AddCategoryAsync(seed.UserId, "Makan");
        var entryId = await _factory.AddEntryAsync(seed.UserId, biaya, makan, "2026-12-10", 45_000);

        await seed.Client.PutAsync(
            $"/api/transactions/{entryId}", new { tanggal = "2026-12-11", platformId = biaya, nominal = 1, bulanAnggaran = "2026-12" });

        var row = (await (await seed.Client.GetAsync("/api/transactions?bulan=2026-12")).ReadJsonAsync())
            .GetProperty("items").EnumerateArray().Single(t => t.GetProperty("id").GetGuid() == entryId);
        row.GetProperty("nominal").GetInt64().Should().Be(45_000);
        row.GetProperty("tanggal").GetString().Should().Be("2026-12-10");
    }

    [Fact]
    public async Task List_IncludesDailyCategoryFields()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var biaya = seed.PlatformIds["Biaya hidup"];
        var makan = await _factory.AddCategoryAsync(seed.UserId, "Makan");
        await _factory.AddEntryAsync(seed.UserId, biaya, makan, "2026-12-10", 45_000);
        await _factory.AddEntryAsync(seed.UserId, biaya, null, "2026-12-09", 10_000);

        var rows = (await (await seed.Client.GetAsync("/api/transactions?bulan=2026-12")).ReadJsonAsync())
            .GetProperty("items").EnumerateArray().ToList();

        var daily = rows.Single(t => t.GetProperty("nominal").GetInt64() == 45_000);
        daily.GetProperty("dailyCategoryId").GetGuid().Should().Be(makan);
        daily.GetProperty("dailyCategoryName").GetString().Should().Be("Makan");
        daily.GetProperty("dailyKind").GetString().Should().Be("expense");
        var plain = rows.Single(t => t.GetProperty("nominal").GetInt64() == 10_000);
        plain.GetProperty("dailyCategoryId").ValueKind.Should().Be(JsonValueKind.Null);
        plain.GetProperty("dailyCategoryName").ValueKind.Should().Be(JsonValueKind.Null);
        plain.GetProperty("dailyKind").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task CreateResponse_HasNullDailyFields()
    {
        var client = await _factory.LoggedInClientAsync();
        var kos = await client.CreatePlatformAsync("Kos", "pengeluaran_rutin");

        var body = await (await client.PostTransactionAsync(kos, "2026-12-05", 100_000)).ReadJsonAsync();

        var transaction = body.GetProperty("transaction");
        transaction.GetProperty("dailyCategoryId").ValueKind.Should().Be(JsonValueKind.Null);
        transaction.GetProperty("dailyKind").ValueKind.Should().Be(JsonValueKind.Null);
    }
}
