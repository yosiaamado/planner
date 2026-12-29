using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Planner.Domain.Common;

namespace Planner.IntegrationTests;

public sealed class DailyOverviewTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public DailyOverviewTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(DailyTestData.Dec10);
    }

    private async Task<BudgetSeedData> SeedAsync(long biayaHidupDec = 2_400_000)
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        await seed.Client.PutCellAsync(seed.PlatformIds["Biaya hidup"], "2026-12", biayaHidupDec);
        await seed.Client.PutCellAsync(seed.PlatformIds["Pemasukan lain"], "2026-12", 0);
        return seed;
    }

    private static long? Long(JsonElement e, string name) => e.GetProperty(name).ValueKind == JsonValueKind.Null ? null : e.GetProperty(name).GetInt64();

    [Fact]
    public async Task WorkedExample_Dec10()
    {
        var seed = await SeedAsync();
        var client = seed.Client;
        var makan = await client.CategoryIdAsync("Makan");
        var transport = await client.CategoryIdAsync("Transport");
        await client.AddEntryAsync("2026-12-02", 300_000, makan);
        await client.AddEntryAsync("2026-12-05", 300_000, makan);
        await client.AddEntryAsync("2026-12-03", 300_000, transport);
        await client.AddEntryAsync("2026-12-10", 45_000, await client.CategoryIdAsync("Belanja"));
        await client.AddEntryAsync("2026-12-08", 150_000, await client.CategoryIdAsync("Pemasukan", "income"));
        await client.PutAsync("/api/daily/budgets", new { bulan = "2026-12", items = new[] { new { categoryId = makan, nominal = 1_200_000L }, new { categoryId = transport, nominal = 300_000L } } });

        var o = await client.OverviewAsync();

        o.GetProperty("bulan").GetString().Should().Be("2026-12");
        o.GetProperty("today").GetString().Should().Be("2026-12-10");
        o.GetProperty("daysInMonth").GetInt32().Should().Be(30);
        o.GetProperty("remainingDays").GetInt32().Should().Be(15);
        o.GetProperty("budget").GetInt64().Should().Be(2_400_000);
        o.GetProperty("spent").GetInt64().Should().Be(945_000);
        o.GetProperty("spentToday").GetInt64().Should().Be(45_000);
        o.GetProperty("sisaBulanIni").GetInt64().Should().Be(1_455_000);
        o.GetProperty("sisaPerHari").GetInt64().Should().Be(97_000);
        o.GetProperty("jatahHariIni").GetInt64().Should().Be(100_000);
        o.GetProperty("sisaHariIni").GetInt64().Should().Be(55_000);
        o.GetProperty("overBudget").GetBoolean().Should().BeFalse();
        o.GetProperty("income").GetProperty("rencana").GetInt64().Should().Be(0);
        o.GetProperty("income").GetProperty("realisasi").GetInt64().Should().Be(150_000);
        o.GetProperty("categoryBudgetTotal").GetInt64().Should().Be(1_500_000);
        var links = o.GetProperty("links");
        links.GetProperty("expense").GetProperty("name").GetString().Should().Be("Biaya hidup");
        links.GetProperty("expense").GetProperty("jenis").GetString().Should().Be("pengeluaran_rutin");
        links.GetProperty("expense").GetProperty("persisted").GetBoolean().Should().BeTrue();
        links.GetProperty("income").GetProperty("name").GetString().Should().Be("Pemasukan lain");

        var perDay = o.GetProperty("perDay").EnumerateArray().ToList();
        perDay.Should().HaveCount(30);
        perDay[15].GetProperty("tanggal").GetString().Should().Be("2026-12-10");
        perDay[15].GetProperty("expense").GetInt64().Should().Be(45_000);
        perDay[13].GetProperty("income").GetInt64().Should().Be(150_000);
        perDay[0].GetProperty("tanggal").GetString().Should().Be("2026-11-25");
        perDay[0].GetProperty("expense").GetInt64().Should().Be(0);

        o.GetProperty("perCategory").EnumerateArray().Select(c => c.GetProperty("name").GetString()).Should().Equal("Makan", "Transport", "Belanja");
        var makanRow = o.Category("Makan");
        (makanRow.GetProperty("spent").GetInt64(), makanRow.GetProperty("budget").GetInt64(), makanRow.GetProperty("sisa").GetInt64(), makanRow.GetProperty("status").GetString())
            .Should().Be((600_000, 1_200_000, 600_000, "aman"));
        o.Category("Transport").GetProperty("status").GetString().Should().Be("hampir");
        o.Category("Transport").GetProperty("sisa").GetInt64().Should().Be(0);
        var belanja = o.Category("Belanja");
        belanja.GetProperty("status").GetString().Should().Be("tanpa_budget");
        belanja.GetProperty("budget").ValueKind.Should().Be(JsonValueKind.Null);
        belanja.GetProperty("sisa").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task SisaPerHari_PastCurrentFutureOverBudgetAndLastDay()
    {
        var seed = await SeedAsync();
        var client = seed.Client;
        await client.PutCellAsync(seed.PlatformIds["Biaya hidup"], "2027-01", 2_400_000);
        await client.PutCellAsync(seed.PlatformIds["Biaya hidup"], "2026-11", 300_000);
        await client.AddEntryAsync("2026-11-20", 100_000, await client.CategoryIdAsync("Makan"));

        var past = await client.OverviewAsync("2026-11");
        past.GetProperty("remainingDays").GetInt32().Should().Be(0);
        Long(past, "sisaPerHari").Should().BeNull();
        Long(past, "jatahHariIni").Should().BeNull();
        Long(past, "sisaHariIni").Should().BeNull();
        past.GetProperty("spentToday").GetInt64().Should().Be(0);
        past.GetProperty("sisaBulanIni").GetInt64().Should().Be(200_000);

        var future = await client.OverviewAsync("2027-01");
        future.GetProperty("remainingDays").GetInt32().Should().Be(31);
        future.GetProperty("sisaPerHari").GetInt64().Should().Be(77_419);
        Long(future, "jatahHariIni").Should().BeNull();
        Long(future, "sisaHariIni").Should().BeNull();

        await client.AddEntryAsync("2026-12-04", 2_500_000, await client.CategoryIdAsync("Belanja"));
        var over = await client.OverviewAsync("2026-12");
        over.GetProperty("sisaBulanIni").GetInt64().Should().Be(-100_000);
        over.GetProperty("sisaPerHari").GetInt64().Should().Be(0);
        over.GetProperty("overBudget").GetBoolean().Should().BeTrue();
        over.GetProperty("jatahHariIni").GetInt64().Should().Be(0);
        over.GetProperty("sisaHariIni").GetInt64().Should().Be(0);

        _factory.Clock.Set(new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.FromHours(7)));
        var last = await client.OverviewAsync();
        last.GetProperty("remainingDays").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task LastDayBeforePayday_RemainingDays1_SisaPerHariEqualsSisa()
    {
        var seed = await SeedAsync();
        await seed.Client.AddEntryAsync("2026-12-04", 400_000, await seed.Client.CategoryIdAsync("Makan"));
        _factory.Clock.Set(new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.FromHours(7)));

        var o = await seed.Client.OverviewAsync();

        o.GetProperty("remainingDays").GetInt32().Should().Be(1);
        o.GetProperty("sisaPerHari").GetInt64().Should().Be(2_000_000);
        o.GetProperty("jatahHariIni").GetInt64().Should().Be(2_000_000);
        o.GetProperty("sisaHariIni").GetInt64().Should().Be(2_000_000);
    }

    [Fact]
    public async Task FromPayday_CurrentMonthIsNext_AndEntriesFollow()
    {
        var seed = await SeedAsync();
        _factory.Clock.Set(new DateTimeOffset(2026, 12, 29, 9, 0, 0, TimeSpan.FromHours(7)));
        await seed.Client.AddEntryAsync("2026-12-29", 40_000, await seed.Client.CategoryIdAsync("Makan"));

        var o = await seed.Client.OverviewAsync();

        o.GetProperty("bulan").GetString().Should().Be("2027-01");
        o.GetProperty("spentToday").GetInt64().Should().Be(40_000);
        o.GetProperty("remainingDays").GetInt32().Should().Be(27);
        o.GetProperty("perDay")[0].GetProperty("tanggal").GetString().Should().Be("2026-12-25");
    }

    [Fact]
    public async Task EntryRecordedUnderCalendarMonths_StaysInItsMonthWhenEdited_AndStaysVisible()
    {
        var seed = await SeedAsync();
        var makan = await seed.Client.CategoryIdAsync("Makan");
        var entry = (await (await seed.Client.PostEntryAsync("2026-12-28", 50_000, makan)).ReadJsonAsync()).GetProperty("id").GetGuid();
        await _factory.WithDbAsync(seed.UserId, async db =>
        {
            var row = await db.Transactions.SingleAsync(t => t.Id == entry);
            row.BulanAnggaran = new YearMonth(2026, 12);
            return await db.SaveChangesAsync();
        });

        var body = new { tanggal = "2026-12-28", nominal = 60_000, categoryId = makan, catatan = "diubah" };
        (await (await seed.Client.PutAsync($"/api/daily/entries/{entry}", body)).ReadJsonAsync()).GetProperty("bulan").GetString().Should().Be("2026-12");

        var perDay = (await seed.Client.OverviewAsync("2026-12")).GetProperty("perDay").EnumerateArray().ToList();
        perDay[^1].GetProperty("tanggal").GetString().Should().Be("2026-12-28");
        perDay.Sum(d => d.GetProperty("expense").GetInt64()).Should().Be(60_000);
    }

    [Fact]
    public async Task NonDailyTransactionOnLinkedPlatform_CountsAsTanpaKategori()
    {
        var seed = await SeedAsync();
        await seed.Client.AddEntryAsync("2026-12-02", 30_000, await seed.Client.CategoryIdAsync("Makan"));
        (await seed.Client.PostTransactionAsync(seed.PlatformIds["Biaya hidup"], "2026-12-05", 45_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        var o = await seed.Client.OverviewAsync();

        o.GetProperty("spent").GetInt64().Should().Be(75_000);
        var bucket = o.GetProperty("perCategory").EnumerateArray().Last();
        bucket.GetProperty("categoryId").ValueKind.Should().Be(JsonValueKind.Null);
        bucket.GetProperty("name").GetString().Should().Be("Tanpa kategori");
        bucket.GetProperty("icon").GetString().Should().Be("circle-ellipsis");
        bucket.GetProperty("warna").GetString().Should().Be("#94A3B8");
        bucket.GetProperty("spent").GetInt64().Should().Be(45_000);
        bucket.GetProperty("status").GetString().Should().Be("tanpa_budget");
    }

    [Fact]
    public async Task CategoryStatus_Thresholds()
    {
        var seed = await SeedAsync();
        var client = seed.Client;
        var makan = await client.CategoryIdAsync("Makan");
        await client.PutAsync("/api/daily/budgets", new { bulan = "2026-12", items = new[] { new { categoryId = makan, nominal = 100_000L } } });

        var expectations = new (long Add, string Status)[] { (79_000, "aman"), (1_000, "hampir"), (20_000, "hampir"), (1_000, "over") };
        foreach (var (add, status) in expectations)
        {
            await client.AddEntryAsync("2026-12-02", add, makan);
            (await client.OverviewAsync()).Category("Makan").GetProperty("status").GetString().Should().Be(status);
        }
    }

    [Fact]
    public async Task NoCandidateLink_200WithNullLinksAndZeros_AndOtherUserSeesNothing()
    {
        var client = await _factory.LoggedInClientAsync();

        var o = await client.OverviewAsync();

        o.GetProperty("links").GetProperty("expense").ValueKind.Should().Be(JsonValueKind.Null);
        o.GetProperty("links").GetProperty("income").ValueKind.Should().Be(JsonValueKind.Null);
        o.GetProperty("budget").GetInt64().Should().Be(0);
        o.GetProperty("spent").GetInt64().Should().Be(0);
        o.GetProperty("perCategory").GetArrayLength().Should().Be(0);
        await (await client.GetAsync("/api/daily/overview?bulan=2900-01")).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }
}
