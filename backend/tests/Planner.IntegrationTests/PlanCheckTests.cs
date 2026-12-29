using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.IntegrationTests;

public sealed class PlanCheckTests : IClassFixture<ApiFixture>
{
    private static readonly DateTimeOffset Today = new(2026, 12, 10, 9, 0, 0, TimeSpan.FromHours(7));
    private readonly ApiFactory _factory;

    public PlanCheckTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(Today);
    }

    private sealed record Seeded(TestClient Client, Guid UserId, Guid Gaji, Guid Kredivo);

    private async Task<Seeded> SeedAsync()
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
        })).StatusCode.Should().Be(HttpStatusCode.OK);
        var gaji = await client.CreatePlatformAsync("Gaji", "pemasukan");
        var kredivo = await client.CreatePlatformAsync("Kredivo", "cicilan_utang");
        return new Seeded(client, await client.UserIdAsync(), gaji, kredivo);
    }

    private static Task<HttpResponseMessage> CheckAsync(TestClient client, Guid platformId, string bulan) =>
        client.PostAsync("/api/plans/checks", new { platformId, bulan });

    private static Task<HttpResponseMessage> UncheckAsync(TestClient client, Guid platformId, string bulan) =>
        client.DeleteAsync($"/api/plans/checks?platformId={platformId}&bulan={bulan}");

    private static async Task<JsonElement> GridAsync(TestClient client, string from = "2026-12", string to = "2027-02") =>
        await (await client.GetAsync($"/api/plans/grid?from={from}&to={to}")).ReadJsonAsync();

    private static async Task<JsonElement?> CellAsync(TestClient client, Guid platformId, string bulan)
    {
        var grid = await GridAsync(client);
        foreach (var group in grid.GetProperty("groups").EnumerateArray())
        {
            foreach (var platform in group.GetProperty("platforms").EnumerateArray().Where(p => p.GetProperty("platformId").GetGuid() == platformId))
            {
                return platform.GetProperty("status").TryGetProperty(bulan, out var cell) ? cell.Clone() : null;
            }
        }

        throw new InvalidOperationException("Platform tidak ada di grid.");
    }

    private Task<List<Transaction>> TransactionsAsync(Seeded s, Guid platformId) =>
        _factory.WithDbAsync(s.UserId, db => db.Transactions.AsNoTracking().Where(t => t.PlatformId == platformId).OrderBy(t => t.CreatedAt).ToListAsync());

    [Fact]
    public async Task Check_NoRealisasi_CreatesTransactionForFullPlan()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Kredivo, "2026-12", 1_500_000);

        var response = await CheckAsync(s.Client, s.Kredivo, "2026-12");

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.ReadJsonAsync();
        body.GetProperty("status").GetString().Should().Be("lunas");
        body.GetProperty("checked").GetBoolean().Should().BeTrue();
        body.GetProperty("check").GetProperty("autoNominal").GetInt64().Should().Be(1_500_000);
        var transaction = (await TransactionsAsync(s, s.Kredivo)).Should().ContainSingle().Subject;
        transaction.Nominal.Should().Be(1_500_000);
        transaction.Tanggal.Should().Be(new DateOnly(2026, 12, 10));
        transaction.BulanAnggaran.Should().Be(new YearMonth(2026, 12));
        transaction.Keterangan.Should().Be("Realisasi rencana");
    }

    [Fact]
    public async Task Check_Partial_CreatesRemainder()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Kredivo, "2026-12", 1_500_000);
        (await s.Client.PostTransactionAsync(s.Kredivo, "2026-12-05", 500_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        (await CheckAsync(s.Client, s.Kredivo, "2026-12")).StatusCode.Should().Be(HttpStatusCode.Created);

        (await TransactionsAsync(s, s.Kredivo)).Select(t => t.Nominal).Should().BeEquivalentTo(new long[] { 500_000, 1_000_000 });
    }

    [Fact]
    public async Task Check_RealisasiAtOrAbovePlan_NoTransaction()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Kredivo, "2026-12", 1_500_000);
        (await s.Client.PostTransactionAsync(s.Kredivo, "2026-12-05", 1_600_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        var response = await CheckAsync(s.Client, s.Kredivo, "2026-12");

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.ReadJsonAsync();
        body.GetProperty("check").GetProperty("autoId").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("status").GetString().Should().Be("lunas");
        body.GetProperty("lebih").GetInt64().Should().Be(100_000);
        (await TransactionsAsync(s, s.Kredivo)).Should().ContainSingle();
    }

    [Fact]
    public async Task Check_PastMonth_UsesDueDay()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Kredivo, "2026-11", 1_000_000);
        await _factory.WithDbAsync(s.UserId, async db =>
        {
            (await db.Platforms.SingleAsync(p => p.Id == s.Kredivo)).TanggalJatuhTempo = 31;
            await db.SaveChangesAsync();
            return 0;
        });

        (await CheckAsync(s.Client, s.Kredivo, "2026-11")).StatusCode.Should().Be(HttpStatusCode.Created);

        (await TransactionsAsync(s, s.Kredivo)).Single().Tanggal.Should().Be(new DateOnly(2026, 11, 30));
    }

    [Fact]
    public async Task Check_Income_CreatesIncomeTransaction()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Gaji, "2026-12", 8_000_000);

        var response = await CheckAsync(s.Client, s.Gaji, "2026-12");

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await response.ReadJsonAsync()).GetProperty("status").GetString().Should().Be("lunas");
        (await TransactionsAsync(s, s.Gaji)).Single().Nominal.Should().Be(8_000_000);
    }

    [Fact]
    public async Task CheckGaji_TransactionDatedOnPayday()
    {
        var s = await SeedAsync();
        _factory.Clock.Set(new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.FromHours(7)));
        await s.Client.PutCellAsync(s.Gaji, "2026-12", 8_000_000);

        (await CheckAsync(s.Client, s.Gaji, "2026-12")).StatusCode.Should().Be(HttpStatusCode.Created);

        var transaction = (await TransactionsAsync(s, s.Gaji)).Should().ContainSingle().Subject;
        transaction.Tanggal.Should().Be(new DateOnly(2026, 11, 25));
        transaction.BulanAnggaran.Should().Be(new YearMonth(2026, 12));
    }

    [Fact]
    public async Task CheckGaji_NextMonth_AllowedOnlyFromPayday()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Gaji, "2027-01", 8_000_000);

        _factory.Clock.Set(new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.FromHours(7)));
        await (await CheckAsync(s.Client, s.Gaji, "2027-01")).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "ADJUSTMENT_FUTURE_MONTH");
        (await TransactionsAsync(s, s.Gaji)).Should().BeEmpty();

        _factory.Clock.Set(new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.FromHours(7)));
        (await CheckAsync(s.Client, s.Gaji, "2027-01")).StatusCode.Should().Be(HttpStatusCode.Created);
        var transaction = (await TransactionsAsync(s, s.Gaji)).Should().ContainSingle().Subject;
        transaction.Tanggal.Should().Be(new DateOnly(2026, 12, 25));
        transaction.BulanAnggaran.Should().Be(new YearMonth(2027, 1));
    }

    [Fact]
    public async Task Grid_NextMonth_GajiFromPayday_ExpenseAnytime()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Gaji, "2027-01", 8_000_000);
        await s.Client.PutCellAsync(s.Kredivo, "2027-01", 1_000_000);

        _factory.Clock.Set(new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.FromHours(7)));
        (await CellAsync(s.Client, s.Gaji, "2027-01")).Should().BeNull();
        (await CellAsync(s.Client, s.Kredivo, "2027-01"))!.Value.GetProperty("checkable").GetBoolean().Should().BeTrue();

        _factory.Clock.Set(new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.FromHours(7)));
        (await CellAsync(s.Client, s.Gaji, "2027-01"))!.Value.GetProperty("checkable").GetBoolean().Should().BeTrue();
        (await CellAsync(s.Client, s.Kredivo, "2027-01"))!.Value.GetProperty("checkable").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task CheckExpense_NextMonthPaidFromSalary_DatedToday()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Kredivo, "2027-01", 1_000_000);
        _factory.Clock.Set(new DateTimeOffset(2026, 12, 28, 9, 0, 0, TimeSpan.FromHours(7)));

        (await CheckAsync(s.Client, s.Kredivo, "2027-01")).StatusCode.Should().Be(HttpStatusCode.Created);

        var transaction = (await TransactionsAsync(s, s.Kredivo)).Should().ContainSingle().Subject;
        transaction.Tanggal.Should().Be(new DateOnly(2026, 12, 28));
        transaction.BulanAnggaran.Should().Be(new YearMonth(2027, 1));
        (await CellAsync(s.Client, s.Kredivo, "2027-01"))!.Value.GetProperty("checked").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task CheckExpense_MonthsAhead_DatedToday_AndUncheckable()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Kredivo, "2027-02", 1_000_000);
        _factory.Clock.Set(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.FromHours(7)));

        (await CheckAsync(s.Client, s.Kredivo, "2027-02")).StatusCode.Should().Be(HttpStatusCode.Created);

        var transaction = (await TransactionsAsync(s, s.Kredivo)).Should().ContainSingle().Subject;
        transaction.Tanggal.Should().Be(new DateOnly(2026, 12, 10));
        transaction.BulanAnggaran.Should().Be(new YearMonth(2027, 2));
        (await CellAsync(s.Client, s.Kredivo, "2027-02"))!.Value.GetProperty("checked").GetBoolean().Should().BeTrue();

        (await UncheckAsync(s.Client, s.Kredivo, "2027-02")).IsSuccessStatusCode.Should().BeTrue();
        (await TransactionsAsync(s, s.Kredivo)).Should().BeEmpty();
    }

    [Fact]
    public async Task CheckGaji_NextMonth_ThenUncheck_DeletesTransactionAndResetsCell()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Gaji, "2027-01", 8_000_000);
        _factory.Clock.Set(new DateTimeOffset(2026, 12, 26, 9, 0, 0, TimeSpan.FromHours(7)));
        (await CheckAsync(s.Client, s.Gaji, "2027-01")).StatusCode.Should().Be(HttpStatusCode.Created);

        (await UncheckAsync(s.Client, s.Gaji, "2027-01")).IsSuccessStatusCode.Should().BeTrue();

        (await TransactionsAsync(s, s.Gaji)).Should().BeEmpty();
        (await CellAsync(s.Client, s.Gaji, "2027-01"))!.Value.GetProperty("checked").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task CheckGaji_TwoMonthsAhead_StillRejected()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Gaji, "2027-02", 8_000_000);
        _factory.Clock.Set(new DateTimeOffset(2026, 12, 31, 9, 0, 0, TimeSpan.FromHours(7)));

        await (await CheckAsync(s.Client, s.Gaji, "2027-02")).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "ADJUSTMENT_FUTURE_MONTH");
    }

    [Fact]
    public async Task Check_Errors()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Kredivo, "2026-12", 1_000_000);
        await s.Client.PutCellAsync(s.Gaji, "2027-02", 1_000_000);
        var harian = await s.Client.CreatePlatformAsync("Biaya hidup", "pengeluaran_rutin");
        var harianMasuk = await s.Client.CreatePlatformAsync("Pemasukan lain", "pemasukan_tambahan");
        var arsip = await s.Client.CreatePlatformAsync("Arsip", "pengeluaran_rutin");
        await s.Client.PutCellAsync(arsip, "2026-12", 100_000);
        await _factory.WithDbAsync(s.UserId, async db =>
        {
            var settings = await db.Settings.SingleAsync();
            settings.DailyExpensePlatformId = harian;
            settings.DailyIncomePlatformId = harianMasuk;
            await db.SaveChangesAsync();
            return 0;
        });
        (await s.Client.PostAsync($"/api/platforms/{arsip}/archive")).StatusCode.Should().Be(HttpStatusCode.OK);

        await (await CheckAsync(s.Client, s.Gaji, "2027-02")).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "ADJUSTMENT_FUTURE_MONTH");
        await (await CheckAsync(s.Client, harian, "2026-12")).AssertProblemAsync(HttpStatusCode.Conflict, "PLATFORM_DAILY_LINKED");
        await (await CheckAsync(s.Client, harianMasuk, "2026-12")).AssertProblemAsync(HttpStatusCode.Conflict, "PLATFORM_DAILY_LINKED");
        await (await CheckAsync(s.Client, s.Gaji, "2026-12")).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "NO_PLAN");
        await (await CheckAsync(s.Client, arsip, "2026-12")).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "PLATFORM_ARCHIVED");
        await (await CheckAsync(s.Client, Guid.NewGuid(), "2026-12")).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        (await CheckAsync(s.Client, s.Kredivo, "2026-12")).StatusCode.Should().Be(HttpStatusCode.Created);
        await (await CheckAsync(s.Client, s.Kredivo, "2026-12")).AssertProblemAsync(HttpStatusCode.Conflict, "PLAN_ALREADY_CHECKED");
        var invalid = await s.Client.PostAsync("/api/plans/checks", new { bulan = "2026-12" });
        await invalid.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await invalid.ReadJsonAsync()).GetProperty("errors").GetProperty("platformId")[0].GetString().Should().Be("Platform wajib diisi.");
    }

    [Fact]
    public async Task Check_TandaiLunasExists_Returns409()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Kredivo, "2026-12", 1_000_000);
        (await s.Client.PostAsync("/api/bills/mark-paid", new { platformId = s.Kredivo, bulan = "2026-12" }))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        await (await CheckAsync(s.Client, s.Kredivo, "2026-12")).AssertProblemAsync(HttpStatusCode.Conflict, "ADJUSTMENT_EXISTS");

        var cell = (await CellAsync(s.Client, s.Kredivo, "2026-12"))!.Value;
        cell.GetProperty("ditandaiLunas").GetBoolean().Should().BeTrue();
        cell.GetProperty("checkable").GetBoolean().Should().BeFalse();
        (await TransactionsAsync(s, s.Kredivo)).Should().BeEmpty();
    }

    [Fact]
    public async Task Uncheck_DeletesCheckAndAutoTransaction()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Kredivo, "2026-12", 1_500_000);
        await CheckAsync(s.Client, s.Kredivo, "2026-12");

        (await UncheckAsync(s.Client, s.Kredivo, "2026-12")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await TransactionsAsync(s, s.Kredivo)).Should().BeEmpty();
        var cell = (await CellAsync(s.Client, s.Kredivo, "2026-12"))!.Value;
        cell.GetProperty("status").GetString().Should().Be("belum");
        cell.GetProperty("checked").GetBoolean().Should().BeFalse();
        await (await UncheckAsync(s.Client, s.Kredivo, "2026-12")).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Uncheck_InvalidQuery_Returns400()
    {
        var s = await SeedAsync();

        var response = await s.Client.DeleteAsync("/api/plans/checks?platformId=bukan-guid");

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        errors.TryGetProperty("platformId", out _).Should().BeTrue();
        errors.TryGetProperty("bulan", out _).Should().BeTrue();
    }

    [Fact]
    public async Task DeleteAutoTransaction_RemovesCheck()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Kredivo, "2026-12", 1_500_000);
        var created = await (await CheckAsync(s.Client, s.Kredivo, "2026-12")).ReadJsonAsync();
        var autoId = created.GetProperty("check").GetProperty("autoId").GetGuid();

        (await s.Client.DeleteAsync($"/api/transactions/{autoId}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var cell = (await CellAsync(s.Client, s.Kredivo, "2026-12"))!.Value;
        cell.GetProperty("checked").GetBoolean().Should().BeFalse();
        cell.GetProperty("status").GetString().Should().Be("belum");
        (await CheckAsync(s.Client, s.Kredivo, "2026-12")).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Check_Cicilan_ReevaluatesLoan()
    {
        var s = await SeedAsync();
        var cair = await s.Client.CreatePlatformAsync("Cair", "pemasukan_tambahan");
        var loanId = await _factory.InsertLoanWithPlanItemAsync(s.UserId, cair, s.Kredivo, new YearMonth(2026, 12), 1_000_000);
        Task<string> StatusAsync() => _factory.WithDbAsync(s.UserId, async db => (await db.Loans.AsNoTracking().SingleAsync(l => l.Id == loanId)).Status.ToString());

        (await CheckAsync(s.Client, s.Kredivo, "2026-12")).StatusCode.Should().Be(HttpStatusCode.Created);
        var viaCheck = await StatusAsync();
        (await UncheckAsync(s.Client, s.Kredivo, "2026-12")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var afterUncheck = await StatusAsync();
        (await s.Client.PostTransactionAsync(s.Kredivo, "2026-12-10", 1_000_000)).StatusCode.Should().Be(HttpStatusCode.Created);
        var viaManual = await StatusAsync();

        viaCheck.Should().Be(viaManual);
        afterUncheck.Should().NotBe(viaCheck);
    }

    [Fact]
    public async Task Proyeksi_CheckedCell_UsesActual()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Kredivo, "2026-12", 1_500_000);
        var created = await (await CheckAsync(s.Client, s.Kredivo, "2026-12")).ReadJsonAsync();
        var autoId = created.GetProperty("check").GetProperty("autoId").GetGuid();
        (await s.Client.PutAsync($"/api/transactions/{autoId}", new
        {
            tanggal = "2026-12-10", bulanAnggaran = "2026-12", platformId = s.Kredivo, nominal = 800_000, keterangan = "Realisasi rencana",
        })).StatusCode.Should().Be(HttpStatusCode.OK);

        var rows = (await (await s.Client.GetAsync("/api/summary?mode=proyeksi")).ReadJsonAsync()).GetProperty("rows").EnumerateArray()
            .ToDictionary(r => r.GetProperty("bulan").GetString()!);

        rows["2026-12"].GetProperty("keluar").GetInt64().Should().Be(800_000);
    }

    [Fact]
    public async Task Grid_ExpenseStatusEveryMonth_IncomeOnlyUpToCurrent()
    {
        var s = await SeedAsync();
        foreach (var bulan in new[] { "2026-12", "2027-01", "2027-02" })
        {
            await s.Client.PutCellAsync(s.Kredivo, bulan, 1_000_000);
            await s.Client.PutCellAsync(s.Gaji, bulan, 8_000_000);
        }

        var grid = await GridAsync(s.Client);
        IEnumerable<string> StatusMonths(Guid id) => grid.GetProperty("groups").EnumerateArray().SelectMany(g => g.GetProperty("platforms").EnumerateArray())
            .Single(p => p.GetProperty("platformId").GetGuid() == id).GetProperty("status").EnumerateObject().Select(p => p.Name);

        StatusMonths(s.Kredivo).Should().Equal("2026-12", "2027-01", "2027-02");
        StatusMonths(s.Gaji).Should().Equal("2026-12");
        grid.GetProperty("tabungan").GetProperty("status").EnumerateObject().Should().BeEmpty();
    }

    [Fact]
    public async Task Grid_ManualTransactionShowsRealisasi()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Kredivo, "2026-12", 1_000_000);
        (await s.Client.PostTransactionAsync(s.Kredivo, "2026-12-05", 700_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        var cell = (await CellAsync(s.Client, s.Kredivo, "2026-12"))!.Value;

        cell.GetProperty("status").GetString().Should().Be("sebagian");
        cell.GetProperty("realisasi").GetInt64().Should().Be(700_000);
        cell.GetProperty("sisa").GetInt64().Should().Be(300_000);
        cell.GetProperty("checked").GetBoolean().Should().BeFalse();
        cell.GetProperty("checkable").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Grid_DailyLinkedRow_NotCheckable()
    {
        var s = await SeedAsync();
        var harian = await s.Client.CreatePlatformAsync("Biaya hidup", "pengeluaran_rutin");
        await s.Client.PutCellAsync(harian, "2026-12", 2_000_000);
        await _factory.WithDbAsync(s.UserId, async db =>
        {
            (await db.Settings.SingleAsync()).DailyExpensePlatformId = harian;
            await db.SaveChangesAsync();
            return 0;
        });

        var cell = (await CellAsync(s.Client, harian, "2026-12"))!.Value;

        cell.GetProperty("checkable").GetBoolean().Should().BeFalse();
        cell.GetProperty("status").GetString().Should().Be("belum");
    }

    [Fact]
    public async Task Grid_SummaryRealisasiAndSavingsFields()
    {
        var s = await SeedAsync();
        await s.Client.PutCellAsync(s.Gaji, "2026-12", 8_000_000);
        await s.Client.PutCellAsync(s.Kredivo, "2026-12", 1_500_000);
        (await s.Client.PutAsync("/api/savings/plan", new { bulan = "2026-12", nominal = 1_000_000 })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await s.Client.PostTransactionAsync(s.Gaji, "2026-12-01", 8_000_000)).StatusCode.Should().Be(HttpStatusCode.Created);
        (await s.Client.PostTransactionAsync(s.Kredivo, "2026-12-05", 1_000_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        var rows = (await GridAsync(s.Client)).GetProperty("summary").EnumerateArray().ToDictionary(r => r.GetProperty("bulan").GetString()!);

        var december = rows["2026-12"];
        december.GetProperty("realisasiSisa").GetInt64().Should().Be(7_000_000);
        december.GetProperty("mutasiTabungan").GetInt64().Should().Be(1_000_000);
        december.GetProperty("tabungan").GetInt64().Should().Be(1_000_000);
        december.GetProperty("totalAset").GetInt64().Should().Be(december.GetProperty("saldo").GetInt64() + 1_000_000);
        rows["2027-01"].GetProperty("realisasiSisa").ValueKind.Should().Be(JsonValueKind.Null);
    }
}
