using System.Net;
using Planner.Domain.Common;

namespace Planner.IntegrationTests;

public sealed class BillTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public BillTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private static async Task<(string Status, long Sisa)> BillOfAsync(HttpResponseMessage response)
    {
        var bill = (await response.ReadJsonAsync()).GetProperty("bill");
        return (bill.GetProperty("status").GetString()!, bill.GetProperty("sisa").GetInt64());
    }

    [Fact]
    public async Task DailyLinkedPlatform_ExcludedFromBills_OnlyWhenPersisted()
    {
        var client = await _factory.LoggedInClientAsync();
        var hidup = await client.CreatePlatformAsync("Biaya hidup", "pengeluaran_rutin");
        var kos = await client.CreatePlatformAsync("Kos", "pengeluaran_rutin");
        await client.PutCellAsync(hidup, "2026-12", 3_000_000);
        await client.PutCellAsync(kos, "2026-12", 1_000_000);

        var before = await (await client.GetAsync("/api/bills?bulan=2026-12")).ReadJsonAsync();
        before.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("platformName").GetString()).Should().Equal("Biaya hidup", "Kos");
        before.GetProperty("summary").GetProperty("totalBills").GetInt32().Should().Be(2);

        await _factory.SetDailyLinkAsync(await client.UserIdAsync(), DailyKind.Expense, hidup);

        var after = await (await client.GetAsync("/api/bills?bulan=2026-12")).ReadJsonAsync();
        after.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("platformName").GetString()).Should().Equal("Kos");
        after.GetProperty("summary").GetProperty("totalBills").GetInt32().Should().Be(1);
        var dashboard = await (await client.GetAsync("/api/dashboard")).ReadJsonAsync();
        dashboard.GetProperty("tagihan").GetProperty("total").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task MarkPaidOnDailyLinked_422()
    {
        var client = await _factory.LoggedInClientAsync();
        var hidup = await client.CreatePlatformAsync("Biaya hidup", "pengeluaran_rutin");
        await client.PutCellAsync(hidup, "2026-12", 3_000_000);
        await _factory.SetDailyLinkAsync(await client.UserIdAsync(), DailyKind.Expense, hidup);

        var response = await client.PostAsync("/api/bills/mark-paid", new { platformId = hidup, bulan = "2026-12" });

        await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "DAILY_PLATFORM_NOT_BILL");
    }

    [Fact]
    public async Task PaylaterADec_PartialThenLunas()
    {
        var client = await _factory.LoggedInClientAsync();
        var paylater = await client.CreatePlatformAsync("Paylater A", "cicilan_utang");
        await client.PutCellAsync(paylater, "2026-12", 2_450_000);

        var first = await BillOfAsync(await client.PostTransactionAsync(paylater, "2026-12-02", 1_500_000));
        var second = await BillOfAsync(await client.PostTransactionAsync(paylater, "2026-12-03", 950_000));

        first.Should().Be(("sebagian", 950_000L));
        second.Should().Be(("lunas", 0L));
        var month = await (await client.GetAsync("/api/bills?bulan=2026-12")).ReadJsonAsync();
        var item = month.GetProperty("items")[0];
        item.GetProperty("rencana").GetInt64().Should().Be(2_450_000);
        item.GetProperty("realisasi").GetInt64().Should().Be(2_450_000);
        month.GetProperty("summary").GetProperty("monthStatus").GetString().Should().Be("lunas");
    }

    [Fact]
    public async Task Bills_DefaultToCurrentMonth_OrderedAndSummarised()
    {
        var client = await _factory.LoggedInClientAsync();
        var kos = await client.CreatePlatformAsync("Kos", "pengeluaran_rutin");
        var paylater = await client.CreatePlatformAsync("Paylater A", "cicilan_utang");
        var gaji = await client.CreatePlatformAsync("Gaji", "pemasukan");
        var ekstra = await client.CreatePlatformAsync("Tanpa rencana", "pengeluaran_rutin");
        await client.PutCellAsync(kos, "2026-12", 1_000_000);
        await client.PutCellAsync(paylater, "2026-12", 500_000);
        await client.PutCellAsync(gaji, "2026-12", 9_000_000);
        await client.PostTransactionAsync(paylater, "2026-12-02", 700_000);
        await client.PostTransactionAsync(ekstra, "2026-12-02", 50_000);

        var body = await (await client.GetAsync("/api/bills")).ReadJsonAsync();

        body.GetProperty("bulan").GetString().Should().Be("2026-12");
        var items = body.GetProperty("items").EnumerateArray().ToList();
        items.Select(i => i.GetProperty("platformName").GetString()).Should().Equal("Kos", "Tanpa rencana", "Paylater A");
        items.Select(i => i.GetProperty("status").GetString()).Should().Equal("belum_bayar", "tanpa_rencana", "lebih_bayar");
        items[2].GetProperty("lebih").GetInt64().Should().Be(200_000);
        var summary = body.GetProperty("summary");
        summary.GetProperty("totalBills").GetInt32().Should().Be(2);
        summary.GetProperty("paidCount").GetInt32().Should().Be(1);
        summary.GetProperty("monthStatus").GetString().Should().Be("belum_lunas");
    }

    [Fact]
    public async Task MarkPaid_CreatesNoTransaction()
    {
        var client = await _factory.LoggedInClientAsync();
        var paylater = await client.CreatePlatformAsync("Paylater A", "cicilan_utang");
        await client.PutCellAsync(paylater, "2026-12", 2_450_000);

        var response = await client.PostAsync("/api/bills/mark-paid", new { platformId = paylater, bulan = "2026-12", catatan = "lunas via app" });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.ReadJsonAsync();
        body.GetProperty("status").GetString().Should().Be("lunas");
        body.GetProperty("sisa").GetInt64().Should().Be(0);
        body.GetProperty("manualLunas").GetProperty("catatan").GetString().Should().Be("lunas via app");
        (await (await client.GetAsync("/api/transactions")).ReadJsonAsync()).GetProperty("total").GetInt64().Should().Be(0);
    }

    [Fact]
    public async Task MarkPaid_Twice_409_AndUndoRestoresBill()
    {
        var client = await _factory.LoggedInClientAsync();
        var paylater = await client.CreatePlatformAsync("Paylater A", "cicilan_utang");
        await client.PutCellAsync(paylater, "2026-12", 2_450_000);
        var first = await (await client.PostAsync("/api/bills/mark-paid", new { platformId = paylater, bulan = "2026-12" })).ReadJsonAsync();

        var second = await client.PostAsync("/api/bills/mark-paid", new { platformId = paylater, bulan = "2026-12" });
        await second.AssertProblemAsync(HttpStatusCode.Conflict, "ADJUSTMENT_EXISTS");

        var id = first.GetProperty("manualLunas").GetProperty("id").GetGuid();
        (await client.DeleteAsync($"/api/bills/mark-paid/{id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.DeleteAsync($"/api/bills/mark-paid/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var bills = await (await client.GetAsync("/api/bills?bulan=2026-12")).ReadJsonAsync();
        bills.GetProperty("items")[0].GetProperty("status").GetString().Should().Be("belum_bayar");
    }

    [Fact]
    public async Task MarkPaid_FutureMonth_422()
    {
        var client = await _factory.LoggedInClientAsync();
        var paylater = await client.CreatePlatformAsync("Paylater A", "cicilan_utang");
        await client.PutCellAsync(paylater, "2027-01", 100);

        var response = await client.PostAsync("/api/bills/mark-paid", new { platformId = paylater, bulan = "2027-01" });

        await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "ADJUSTMENT_FUTURE_MONTH");
    }

    [Fact]
    public async Task MarkPaid_NoPlan_422()
    {
        var client = await _factory.LoggedInClientAsync();
        var paylater = await client.CreatePlatformAsync("Paylater A", "cicilan_utang");

        var response = await client.PostAsync("/api/bills/mark-paid", new { platformId = paylater, bulan = "2026-12" });

        await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "NO_BILL");
    }

    [Fact]
    public async Task MarkPaid_IncomePlatform_422_ForeignPlatform_404_MissingFields_400()
    {
        var owner = await _factory.LoggedInClientAsync();
        var other = await _factory.LoggedInClientAsync();
        var gaji = await owner.CreatePlatformAsync("Gaji", "pemasukan");
        await owner.PutCellAsync(gaji, "2026-12", 100);

        await (await owner.PostAsync("/api/bills/mark-paid", new { platformId = gaji, bulan = "2026-12" }))
            .AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "PLATFORM_JENIS_MISMATCH");
        await (await other.PostAsync("/api/bills/mark-paid", new { platformId = gaji, bulan = "2026-12" }))
            .AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await owner.PostAsync("/api/bills/mark-paid", new { })).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task UnmarkPaid_OtherUsersAdjustment_404()
    {
        var owner = await _factory.LoggedInClientAsync();
        var other = await _factory.LoggedInClientAsync();
        var paylater = await owner.CreatePlatformAsync("Paylater A", "cicilan_utang");
        await owner.PutCellAsync(paylater, "2026-12", 100);
        var id = (await (await owner.PostAsync("/api/bills/mark-paid", new { platformId = paylater, bulan = "2026-12" })).ReadJsonAsync())
            .GetProperty("manualLunas").GetProperty("id").GetGuid();

        (await other.DeleteAsync($"/api/bills/mark-paid/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await (await owner.GetAsync("/api/bills?bulan=2026-12")).ReadJsonAsync()).GetProperty("items")[0]
            .GetProperty("status").GetString().Should().Be("lunas");
    }

    [Fact]
    public async Task Unauthenticated_401()
    {
        await (await _factory.CreateClient().GetAsync("/api/bills")).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }
}
