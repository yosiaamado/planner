using System.Net;
using System.Text.Json;
using Planner.Domain.Common;

using Planner.TestSupport;

namespace Planner.IntegrationTests;

public sealed class DashboardTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public DashboardTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private async Task<BudgetSeedData> LinkedSeedAsync()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        await _factory.SetDailyLinkAsync(seed.UserId, DailyKind.Expense, seed.PlatformIds["Biaya hidup"]);
        return seed;
    }

    [Fact]
    public async Task SeedDec2026_WarnsJan2027Minus()
    {
        var seed = await LinkedSeedAsync();

        var body = await (await seed.Client.GetAsync("/api/dashboard")).ReadJsonAsync();

        body.GetProperty("today").GetString().Should().Be("2026-12-01");
        body.GetProperty("currentMonth").GetString().Should().Be("2026-12");
        body.GetProperty("saldoSekarang").GetInt64().Should().Be(ExampleData.SaldoAwal);
        var peringatan = body.GetProperty("peringatan").EnumerateArray().ToList();
        peringatan.Should().HaveCount(1);
        peringatan[0].GetProperty("level").GetString().Should().Be("minus");
        peringatan[0].GetProperty("bulan").GetString().Should().Be("2027-01");
        peringatan[0].GetProperty("saldo").GetInt64().Should().Be(ExampleData.Jan2027.Saldo);

        var bebasUtang = body.GetProperty("bebasUtang");
        bebasUtang.GetProperty("bulanTerakhir").GetString().Should().Be("2027-12");
        bebasUtang.GetProperty("sisaCicilanBulanIni").GetInt64().Should().Be(ExampleData.Dashboard.GetProperty("sisaCicilanBulanIni").GetInt64());
        bebasUtang.GetProperty("sisaCicilanSetelahBulanIni").GetInt64().Should().Be(ExampleData.Dashboard.GetProperty("sisaCicilanSetelahBulanIni").GetInt64());
        body.GetProperty("tabunganAman").GetProperty("bulanIni").GetInt64().Should().Be(0);
        body.GetProperty("tabunganAman").GetProperty("akhirProyeksi").GetInt64().Should().Be(ExampleData.Dashboard.GetProperty("tabunganAmanAkhirProyeksi").GetInt64());

        var rencana = body.GetProperty("bulanIni").GetProperty("rencana");
        rencana.GetProperty("masuk").GetInt64().Should().Be(ExampleData.Dec2026.Masuk);
        rencana.GetProperty("keluar").GetInt64().Should().Be(ExampleData.Dec2026.Keluar);
        rencana.GetProperty("sisa").GetInt64().Should().Be(ExampleData.Dec2026.Sisa);
        body.GetProperty("bulanIni").GetProperty("realisasi").GetProperty("masuk").GetInt64().Should().Be(0);
        body.GetProperty("tagihan").GetProperty("total").GetInt32().Should().Be(ExampleData.Dashboard.GetProperty("tagihanTotal").GetInt32());
        body.GetProperty("tagihan").GetProperty("lunas").GetInt32().Should().Be(0);
        body.GetProperty("tagihanBelumLunas").GetArrayLength().Should().Be(ExampleData.Dashboard.GetProperty("tagihanTotal").GetInt32());
        var proyeksi = body.GetProperty("proyeksi").EnumerateArray().ToList();
        proyeksi.Should().HaveCount(ExampleData.Dashboard.GetProperty("proyeksiCount").GetInt32());
        proyeksi[0].GetProperty("saldo").GetInt64().Should().Be(ExampleData.Dec2026.Saldo);
        proyeksi[1].GetProperty("saldo").GetInt64().Should().Be(ExampleData.Jan2027.Saldo);
        body.GetProperty("bufferMinimum").GetInt64().Should().Be(ExampleData.Buffer);
    }

    [Fact]
    public async Task FullyPaidBill_DisappearsFromBelumLunas()
    {
        var seed = await LinkedSeedAsync();
        await seed.AddTransactionAsync(_factory, "Paylater A", new DateOnly(2026, 12, 1), new YearMonth(2026, 12), 2_450_000);

        var body = await (await seed.Client.GetAsync("/api/dashboard")).ReadJsonAsync();

        body.GetProperty("tagihanBelumLunas").EnumerateArray().Select(b => b.GetProperty("platformName").GetString())
            .Should().NotContain("Paylater A");
        body.GetProperty("tagihan").GetProperty("lunas").GetInt32().Should().Be(1);
        body.GetProperty("tagihan").GetProperty("total").GetInt32().Should().Be(ExampleData.Dashboard.GetProperty("tagihanTotal").GetInt32());
        body.GetProperty("saldoSekarang").GetInt64().Should().Be(ExampleData.SaldoAwal - 2_450_000);
    }

    [Fact]
    public async Task PartialBill_StaysListedWithSisa()
    {
        var seed = await LinkedSeedAsync();
        await seed.AddTransactionAsync(_factory, "Paylater A", new DateOnly(2026, 12, 1), new YearMonth(2026, 12), 1_500_000);

        var body = await (await seed.Client.GetAsync("/api/dashboard")).ReadJsonAsync();

        var paylater = body.GetProperty("tagihanBelumLunas").EnumerateArray().Single(b => b.GetProperty("platformName").GetString() == "Paylater A");
        paylater.GetProperty("status").GetString().Should().Be("sebagian");
        paylater.GetProperty("rencana").GetInt64().Should().Be(2_450_000);
        paylater.GetProperty("realisasi").GetInt64().Should().Be(1_500_000);
        paylater.GetProperty("sisa").GetInt64().Should().Be(950_000);
        paylater.GetProperty("manualLunas").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("bebasUtang").GetProperty("sisaCicilanBulanIni").GetInt64().Should().Be(ExampleData.Dashboard.GetProperty("sisaCicilanBulanIni").GetInt64() - 1_500_000);
    }

    [Fact]
    public async Task ManualLunas_CountsAsPaid_NotListed()
    {
        var seed = await LinkedSeedAsync();
        await seed.MarkPaidAsync(_factory, "Paylater A", new YearMonth(2026, 12));

        var body = await (await seed.Client.GetAsync("/api/dashboard")).ReadJsonAsync();

        body.GetProperty("tagihan").GetProperty("lunas").GetInt32().Should().Be(1);
        body.GetProperty("tagihanBelumLunas").EnumerateArray().Select(b => b.GetProperty("platformName").GetString())
            .Should().NotContain("Paylater A");
    }

    [Fact]
    public async Task SaldoSekarang_IsCashViewByTanggal_SignedByJenis()
    {
        var seed = await LinkedSeedAsync();
        await seed.AddTransactionAsync(_factory, "Gaji", new DateOnly(2026, 12, 1), new YearMonth(2026, 12), 5_000_000);
        await seed.AddTransactionAsync(_factory, "Kos", new DateOnly(2026, 12, 1), new YearMonth(2026, 12), 2_000_000);
        await seed.AddTransactionAsync(_factory, "Kos", new DateOnly(2026, 11, 30), new YearMonth(2026, 11), 111);
        await seed.AddTransactionAsync(_factory, "Kos", new DateOnly(2026, 12, 2), new YearMonth(2026, 12), 222);

        var body = await (await seed.Client.GetAsync("/api/dashboard")).ReadJsonAsync();

        body.GetProperty("saldoSekarang").GetInt64().Should().Be(ExampleData.SaldoAwal + 5_000_000 - 2_000_000);
    }

    [Fact]
    public async Task BufferWarning_WhenSaldoBetweenZeroAndBuffer()
    {
        var seed = await LinkedSeedAsync();
        await seed.SetPlanAsync(_factory, "Pemasukan lain", new YearMonth(2027, 1), 100_000 - ExampleData.Jan2027.Saldo);

        var peringatan = (await (await seed.Client.GetAsync("/api/dashboard")).ReadJsonAsync()).GetProperty("peringatan");

        peringatan.GetArrayLength().Should().Be(1);
        peringatan[0].GetProperty("level").GetString().Should().Be("buffer");
        peringatan[0].GetProperty("bulan").GetString().Should().Be("2027-01");
        peringatan[0].GetProperty("saldo").GetInt64().Should().Be(100_000);
    }

    [Fact]
    public async Task ArchivedPlatformStillCountedInDashboard()
    {
        var seed = await LinkedSeedAsync();
        await seed.ArchiveAsync(_factory, "Kartu Kredit B");

        var body = await (await seed.Client.GetAsync("/api/dashboard")).ReadJsonAsync();

        body.GetProperty("bulanIni").GetProperty("rencana").GetProperty("keluar").GetInt64().Should().Be(ExampleData.Dec2026.Keluar);
        body.GetProperty("tagihan").GetProperty("total").GetInt32().Should().Be(ExampleData.Dashboard.GetProperty("tagihanTotal").GetInt32());
        body.GetProperty("tagihanBelumLunas").EnumerateArray().Select(b => b.GetProperty("platformName").GetString())
            .Should().Contain("Kartu Kredit B");
        body.GetProperty("bebasUtang").GetProperty("sisaCicilanBulanIni").GetInt64()
            .Should().Be(ExampleData.Dashboard.GetProperty("sisaCicilanBulanIni").GetInt64());
    }

    [Fact]
    public async Task PlanStartingAfterCurrentMonth_StillReportsBillsAndRemainingInstalments()
    {
        var seed = await LinkedSeedAsync();
        _factory.Clock.Set(new DateTimeOffset(2026, 11, 15, 9, 0, 0, TimeSpan.FromHours(7)));
        try
        {
            var body = await (await seed.Client.GetAsync("/api/dashboard")).ReadJsonAsync();

            body.GetProperty("currentMonth").GetString().Should().Be("2026-11");
            body.GetProperty("bebasUtang").GetProperty("sisaCicilanSetelahBulanIni").GetInt64()
                .Should().Be(ExampleData.Dec2026.SisaCicilanKeDepan + ExampleData.Dec2026.CicilanUtang);
        }
        finally
        {
            _factory.Clock.Set(TestClock.Start);
        }
    }

    [Fact]
    public async Task OtherUser_SeesOwnEmptyDashboard()
    {
        await BudgetSeedData.CreateAsync(_factory);
        var other = await _factory.LoggedInClientAsync();

        var body = await (await other.GetAsync("/api/dashboard")).ReadJsonAsync();

        body.GetProperty("saldoSekarang").GetInt64().Should().Be(0);
        body.GetProperty("tagihan").GetProperty("total").GetInt32().Should().Be(0);
        body.GetProperty("bebasUtang").GetProperty("bulanTerakhir").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Unauthenticated_401()
    {
        var response = await _factory.CreateClient().GetAsync("/api/dashboard");

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }
}
