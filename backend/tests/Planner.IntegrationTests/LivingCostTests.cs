using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Planner.IntegrationTests;

public sealed class LivingCostTests : IClassFixture<ApiFixture>
{
    private static readonly DateTimeOffset Today = new(2026, 12, 3, 9, 0, 0, TimeSpan.FromHours(7));
    private readonly ApiFactory _factory;

    public LivingCostTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(Today);
    }

    private sealed record Seeded(TestClient Client, Guid UserId, Guid Daily);

    private async Task<Seeded> SeedAsync(bool configureDaily = true)
    {
        _factory.Clock.Set(Today);
        var client = await _factory.LoggedInClientAsync();
        (await client.PutAsync("/api/settings", new
        {
            saldoAwal = 5_000_000, tanggalSaldoAwal = "2026-11-01", bulanMulaiRencana = "2026-11", gajiDefault = 0,
            tanggalBatasGaji = 25, targetTabunganPerBulan = 0, bufferMinimum = 0,
        })).StatusCode.Should().Be(HttpStatusCode.OK);
        var daily = await client.CreatePlatformAsync("Biaya hidup", "pengeluaran_rutin");
        var userId = await client.UserIdAsync();
        if (configureDaily)
        {
            await _factory.WithDbAsync(userId, async db =>
            {
                (await db.Settings.SingleAsync()).DailyExpensePlatformId = daily;
                await db.SaveChangesAsync();
                return 0;
            });
        }

        return new Seeded(client, userId, daily);
    }

    private static async Task<JsonElement> GetAsync(TestClient client, string query = "")
    {
        var response = await client.GetAsync("/api/living-cost" + query);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.ReadJsonAsync();
    }

    private async Task PlanAsync(Seeded s, string bulan, long nominal)
    {
        await _factory.WithDbAsync(s.UserId, async db =>
        {
            db.PlanItems.Add(new Planner.Domain.Entities.PlanItem
            {
                UserId = s.UserId, PlatformId = s.Daily, Bulan = Planner.Domain.Common.YearMonth.Parse(bulan), Nominal = nominal,
            });
            await db.SaveChangesAsync();
            return 0;
        });
    }

    [Fact]
    public async Task Terpakai_ByDateNotBulanAnggaran()
    {
        var s = await SeedAsync();
        await PlanAsync(s, "2026-12", 3_000_000);
        (await s.Client.PostTransactionAsync(s.Daily, "2026-11-24", 7_000)).StatusCode.Should().Be(HttpStatusCode.Created);
        (await s.Client.PostTransactionAsync(s.Daily, "2026-11-26", 20_000)).StatusCode.Should().Be(HttpStatusCode.Created);
        (await s.Client.PostTransactionAsync(s.Daily, "2026-12-02", 30_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await GetAsync(s.Client);

        var pacing = body.GetProperty("pacing");
        pacing.GetProperty("bulan").GetString().Should().Be("2026-12");
        pacing.GetProperty("periodeMulai").GetString().Should().Be("2026-11-25");
        pacing.GetProperty("periodeSelesai").GetString().Should().Be("2026-12-24");
        pacing.GetProperty("terpakai").GetInt64().Should().Be(50_000);
        pacing.GetProperty("rencana").GetInt64().Should().Be(3_000_000);
        pacing.GetProperty("jatahPerHari").GetInt64().Should().Be(100_000);
        body.GetProperty("dailyPlatformId").GetGuid().Should().Be(s.Daily);
        var estimasi = body.GetProperty("estimasi");
        estimasi.GetProperty("jumlahBulan").GetInt32().Should().Be(1);
        estimasi.GetProperty("bulan")[0].GetProperty("realisasi").GetInt64().Should().Be(7_000);
        estimasi.GetProperty("tren").GetString().Should().Be("stabil");
    }

    [Theory]
    [InlineData("2026-11-25", 1, 30, 30)]
    [InlineData("2026-12-24", 30, 30, 1)]
    [InlineData("2026-12-25", 1, 31, 31)]
    public async Task Pacing_PaydayAndLastDayOfPeriod(string today, int berjalan, int hariPeriode, int tersisa)
    {
        var s = await SeedAsync();
        _factory.Clock.Set(DateTimeOffset.Parse(today + "T09:00:00+07:00"));
        await PlanAsync(s, "2026-12", 3_000_000);
        await PlanAsync(s, "2027-01", 3_100_000);

        var pacing = (await GetAsync(s.Client)).GetProperty("pacing");

        pacing.GetProperty("hariBerjalan").GetInt32().Should().Be(berjalan);
        pacing.GetProperty("hariPeriode").GetInt32().Should().Be(hariPeriode);
        pacing.GetProperty("hariTersisa").GetInt32().Should().Be(tersisa);
    }

    [Fact]
    public async Task Terpakai_ExcludesFutureDatedTransactions()
    {
        var s = await SeedAsync();
        await PlanAsync(s, "2026-12", 3_000_000);
        (await s.Client.PostTransactionAsync(s.Daily, "2026-12-03", 10_000)).StatusCode.Should().Be(HttpStatusCode.Created);
        (await s.Client.PostTransactionAsync(s.Daily, "2026-12-04", 99_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        (await GetAsync(s.Client)).GetProperty("pacing").GetProperty("terpakai").GetInt64().Should().Be(10_000);
    }

    [Fact]
    public async Task NoDailyPlatform()
    {
        var s = await SeedAsync(configureDaily: false);

        var body = await GetAsync(s.Client);

        body.GetProperty("dailyPlatformId").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("pacing").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("estimasi").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("peringatan").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task NoHistory_EstimasiNullAndNoWarnings()
    {
        var s = await SeedAsync();
        await PlanAsync(s, "2026-12", 3_000_000);

        var body = await GetAsync(s.Client);

        body.GetProperty("pacing").GetProperty("terpakai").GetInt64().Should().Be(0);
        body.GetProperty("estimasi").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("peringatan").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Peringatan_FlagsMonthWhereLivingMoneyIsBelowAverage()
    {
        var s = await SeedAsync();
        var gaji = await s.Client.CreatePlatformAsync("Gaji", "pemasukan");
        await PlanAsync(s, "2026-12", 3_000_000);
        await PlanAsync(s, "2027-01", 3_000_000);
        await s.Client.PutCellAsync(gaji, "2027-01", 2_000_000);
        (await s.Client.PostTransactionAsync(s.Daily, "2026-11-10", 3_000_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await GetAsync(s.Client, "?from=2026-12&to=2027-02");

        var item = body.GetProperty("peringatan").EnumerateArray().Single(p => p.GetProperty("bulan").GetString() == "2027-01");
        item.GetProperty("estimasi").GetInt64().Should().Be(3_000_000);
        item.GetProperty("sisaUntukHidup").GetInt64().Should().Be(2_000_000);
        item.GetProperty("kurang").GetInt64().Should().Be(1_000_000);
    }

    [Fact]
    public async Task Peringatan_CoversMonthsBeyondDefaultProjectionWindow()
    {
        var s = await SeedAsync();
        await PlanAsync(s, "2026-12", 3_000_000);
        (await s.Client.PostTransactionAsync(s.Daily, "2026-11-10", 3_000_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await GetAsync(s.Client, "?from=2026-12&to=2028-06");

        var months = body.GetProperty("peringatan").EnumerateArray().Select(p => p.GetProperty("bulan").GetString()).ToList();
        months.Should().Contain("2028-03").And.Contain("2028-06");
    }

    [Fact]
    public async Task InvalidRange_AndUnauthenticated()
    {
        var s = await SeedAsync();

        var response = await s.Client.GetAsync("/api/living-cost?from=2026-12&to=2026-11");

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("to", out _).Should().BeTrue();
        await (await _factory.CreateClient().GetAsync("/api/living-cost")).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }
}
