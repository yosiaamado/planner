using System.Net;
using System.Text.Json;

namespace Planner.IntegrationTests;

public sealed class PlanTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public PlanTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private static JsonElement Cell(JsonElement grid, string jenis, Guid platformId, string month) =>
        grid.GetProperty("groups").EnumerateArray().Single(g => g.GetProperty("jenis").GetString() == jenis)
            .GetProperty("platforms").EnumerateArray().Single(p => p.GetProperty("platformId").GetGuid() == platformId)
            .GetProperty("cells").GetProperty(month);

    [Fact]
    public async Task PutCell_CreatesUpdatesAndDeletes_GridShowsCells()
    {
        var client = await _factory.LoggedInClientAsync();
        var kos = await client.CreatePlatformAsync("Kos", "pengeluaran_rutin");

        var created = await client.PutAsync("/api/plans/cell", new { platformId = kos, bulan = "2026-12", nominal = 1_000_000, catatan = "awal" });
        await client.PutCellAsync(kos, "2026-12", 1_500_000);
        await client.PutCellAsync(kos, "2027-01", 700_000);

        created.StatusCode.Should().Be(HttpStatusCode.OK);
        var grid = await (await client.GetAsync("/api/plans/grid?from=2026-12&to=2027-02")).ReadJsonAsync();
        grid.GetProperty("months").EnumerateArray().Select(m => m.GetString()).Should().Equal("2026-12", "2027-01", "2027-02");
        var cell = Cell(grid, "pengeluaran_rutin", kos, "2026-12");
        cell.GetProperty("nominal").GetInt64().Should().Be(1_500_000);
        cell.GetProperty("manualNominal").GetInt64().Should().Be(1_500_000);
        cell.GetProperty("loanNominal").GetInt64().Should().Be(0);
        cell.GetProperty("locked").GetBoolean().Should().BeFalse();
        grid.GetProperty("groups").EnumerateArray().Single(g => g.GetProperty("jenis").GetString() == "pengeluaran_rutin")
            .GetProperty("platforms")[0].GetProperty("total").GetInt64().Should().Be(2_200_000);

        await client.PutCellAsync(kos, "2026-12", 0);
        var after = await (await client.GetAsync("/api/plans/grid?from=2026-12&to=2027-02")).ReadJsonAsync();
        after.GetProperty("groups").EnumerateArray().Single(g => g.GetProperty("jenis").GetString() == "pengeluaran_rutin")
            .GetProperty("platforms")[0].GetProperty("cells").TryGetProperty("2026-12", out _).Should().BeFalse();
    }

    [Fact]
    public async Task PutCell_Invalid_400_ForeignPlatform_404_Archived_422()
    {
        var owner = await _factory.LoggedInClientAsync();
        var other = await _factory.LoggedInClientAsync();
        var kos = await owner.CreatePlatformAsync("Kos", "pengeluaran_rutin");

        await (await owner.PutAsync("/api/plans/cell", new { platformId = kos, bulan = "2026-12", nominal = -1 })).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await (await owner.PutAsync("/api/plans/cell", new { platformId = kos, bulan = "2026-12", nominal = 1_000_000_000_001 })).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await (await other.PutAsync("/api/plans/cell", new { platformId = kos, bulan = "2026-12", nominal = 5 })).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");

        await owner.PostAsync($"/api/platforms/{kos}/archive");
        await (await owner.PutAsync("/api/plans/cell", new { platformId = kos, bulan = "2026-12", nominal = 5 })).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "PLATFORM_ARCHIVED");
    }

    [Fact]
    public async Task PutCell_LockedByLoan_409()
    {
        var client = await _factory.LoggedInClientAsync();
        var userId = await client.UserIdAsync();
        var cair = await client.CreatePlatformAsync("Pinjam", "pemasukan_tambahan");
        var cicilan = await client.CreatePlatformAsync("Bayar", "cicilan_utang");
        await _factory.InsertLoanWithPlanItemAsync(userId, cair, cicilan, new(2027, 1), 2_250_000);

        var response = await client.PutAsync("/api/plans/cell", new { platformId = cicilan, bulan = "2027-01", nominal = 1 });
        var clear = await client.PutAsync("/api/plans/cell", new { platformId = cicilan, bulan = "2027-01", nominal = 0 });

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "PLAN_LOCKED_BY_LOAN");
        (await response.ReadJsonAsync()).GetProperty("months").EnumerateArray().Select(m => m.GetString()).Should().Equal("2027-01");
        clear.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var grid = await (await client.GetAsync("/api/plans/grid?from=2027-01&to=2027-01")).ReadJsonAsync();
        var cell = Cell(grid, "cicilan_utang", cicilan, "2027-01");
        cell.GetProperty("locked").GetBoolean().Should().BeTrue();
        cell.GetProperty("loanNominal").GetInt64().Should().Be(2_250_000);
        cell.GetProperty("loanIds").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task Fill_Range_Atomic_WhenALockedCellIsInRange()
    {
        var client = await _factory.LoggedInClientAsync();
        var userId = await client.UserIdAsync();
        var cair = await client.CreatePlatformAsync("Pinjam", "pemasukan_tambahan");
        var cicilan = await client.CreatePlatformAsync("Bayar", "cicilan_utang");
        await _factory.InsertLoanWithPlanItemAsync(userId, cair, cicilan, new(2027, 2), 2_250_000);

        var response = await client.PostAsync("/api/plans/fill", new { platformId = cicilan, from = "2027-01", to = "2027-03", nominal = 100_000, onlyEmpty = false });

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "PLAN_LOCKED_BY_LOAN");
        (await response.ReadJsonAsync()).GetProperty("months").EnumerateArray().Select(m => m.GetString()).Should().Equal("2027-02");
        var grid = await (await client.GetAsync("/api/plans/grid?from=2027-01&to=2027-03")).ReadJsonAsync();
        grid.GetProperty("groups").EnumerateArray().Single(g => g.GetProperty("jenis").GetString() == "cicilan_utang")
            .GetProperty("platforms")[0].GetProperty("cells").EnumerateObject().Select(c => c.Name).Should().Equal("2027-02");
    }

    [Fact]
    public async Task Fill_WritesRange_OnlyEmptySkipsFilledAndLocked_ZeroClears()
    {
        var client = await _factory.LoggedInClientAsync();
        var gaji = await client.CreatePlatformAsync("Gaji", "pemasukan");
        await client.PutCellAsync(gaji, "2027-02", 9_999);

        var all = await (await client.PostAsync("/api/plans/fill", new { platformId = gaji, from = "2027-01", to = "2027-04", nominal = 9_100_000, onlyEmpty = true })).ReadJsonAsync();
        all.GetProperty("updated").GetInt32().Should().Be(3);
        all.GetProperty("skipped").GetInt32().Should().Be(1);

        var overwrite = await (await client.PostAsync("/api/plans/fill", new { platformId = gaji, from = "2027-01", to = "2027-02", nominal = 1 })).ReadJsonAsync();
        overwrite.GetProperty("updated").GetInt32().Should().Be(2);
        var grid = await (await client.GetAsync("/api/plans/grid?from=2027-01&to=2027-04")).ReadJsonAsync();
        Cell(grid, "pemasukan", gaji, "2027-02").GetProperty("nominal").GetInt64().Should().Be(1);
        Cell(grid, "pemasukan", gaji, "2027-03").GetProperty("nominal").GetInt64().Should().Be(9_100_000);

        var clear = await (await client.PostAsync("/api/plans/fill", new { platformId = gaji, from = "2027-01", to = "2027-04", nominal = 0 })).ReadJsonAsync();
        clear.GetProperty("updated").GetInt32().Should().Be(4);
    }

    [Fact]
    public async Task Fill_RangeOver36Months_Reversed_Archived_400_422()
    {
        var client = await _factory.LoggedInClientAsync();
        var kos = await client.CreatePlatformAsync("Kos", "pengeluaran_rutin");

        await (await client.PostAsync("/api/plans/fill", new { platformId = kos, from = "2026-01", to = "2029-01", nominal = 1 })).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await client.PostAsync("/api/plans/fill", new { platformId = kos, from = "2026-01", to = "2028-12", nominal = 1 })).StatusCode.Should().Be(HttpStatusCode.OK);
        await (await client.PostAsync("/api/plans/fill", new { platformId = kos, from = "2027-03", to = "2027-01", nominal = 1 })).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");

        await client.PostAsync($"/api/platforms/{kos}/archive");
        await (await client.PostAsync("/api/plans/fill", new { platformId = kos, from = "2030-01", to = "2030-02", nominal = 1 })).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "PLATFORM_ARCHIVED");
    }

    [Fact]
    public async Task CopyMonth_SkipsLoanArchivedAndExisting_OverwriteReplaces()
    {
        var client = await _factory.LoggedInClientAsync();
        var userId = await client.UserIdAsync();
        var cair = await client.CreatePlatformAsync("Pinjam", "pemasukan_tambahan");
        var cicilan = await client.CreatePlatformAsync("Bayar", "cicilan_utang");
        var kos = await client.CreatePlatformAsync("Kos", "pengeluaran_rutin");
        var makan = await client.CreatePlatformAsync("Makan", "pengeluaran_rutin");
        var lama = await client.CreatePlatformAsync("Lama", "pengeluaran_rutin");
        var baru = await client.CreatePlatformAsync("Baru", "pengeluaran_rutin");
        foreach (var (id, nominal) in new[] { (cicilan, 111L), (kos, 1_000_000L), (makan, 500_000L), (lama, 70L), (baru, 30L) })
        {
            await client.PutCellAsync(id, "2026-12", nominal);
        }

        await _factory.InsertLoanWithPlanItemAsync(userId, cair, cicilan, new(2027, 1), 2_250_000);
        await client.PutCellAsync(kos, "2027-01", 999);
        (await client.PostTransactionAsync(lama, "2026-12-05", 10)).StatusCode.Should().Be(HttpStatusCode.Created);
        await client.PostAsync($"/api/platforms/{lama}/archive");

        var first = await (await client.PostAsync("/api/plans/copy-month", new { sourceMonth = "2026-12", targetMonth = "2027-01", overwrite = false })).ReadJsonAsync();
        first.GetProperty("copied").GetInt32().Should().Be(2);
        first.GetProperty("skipped").GetInt32().Should().Be(3);
        var grid = await (await client.GetAsync("/api/plans/grid?from=2027-01&to=2027-01")).ReadJsonAsync();
        Cell(grid, "pengeluaran_rutin", kos, "2027-01").GetProperty("nominal").GetInt64().Should().Be(999);
        Cell(grid, "pengeluaran_rutin", makan, "2027-01").GetProperty("nominal").GetInt64().Should().Be(500_000);
        Cell(grid, "cicilan_utang", cicilan, "2027-01").GetProperty("manualNominal").GetInt64().Should().Be(0);

        var second = await (await client.PostAsync("/api/plans/copy-month", new { sourceMonth = "2026-12", targetMonth = "2027-01", overwrite = true })).ReadJsonAsync();
        second.GetProperty("copied").GetInt32().Should().Be(3);
        second.GetProperty("skipped").GetInt32().Should().Be(2);
        var after = await (await client.GetAsync("/api/plans/grid?from=2027-01&to=2027-01")).ReadJsonAsync();
        Cell(after, "pengeluaran_rutin", kos, "2027-01").GetProperty("nominal").GetInt64().Should().Be(1_000_000);
    }

    [Fact]
    public async Task CopyMonth_SameMonth_400()
    {
        var client = await _factory.LoggedInClientAsync();

        await (await client.PostAsync("/api/plans/copy-month", new { sourceMonth = "2026-12", targetMonth = "2026-12" })).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Grid_ArchivedPlatformIsHidden_AllJenisGroupsPresent()
    {
        var client = await _factory.LoggedInClientAsync();
        var withCells = await client.CreatePlatformAsync("Punya sel", "pengeluaran_rutin");
        var empty = await client.CreatePlatformAsync("Kosong", "pengeluaran_rutin");
        await client.PutCellAsync(withCells, "2026-12", 10);
        await client.PostAsync($"/api/platforms/{withCells}/archive");
        await client.PostAsync($"/api/platforms/{empty}/archive");

        var grid = await (await client.GetAsync("/api/plans/grid?from=2026-12&to=2026-12")).ReadJsonAsync();

        grid.GetProperty("groups").EnumerateArray().Select(g => g.GetProperty("jenis").GetString())
            .Should().Equal("pemasukan", "pemasukan_tambahan", "biaya_tetap", "pengeluaran_rutin", "cicilan_utang");
        grid.GetProperty("groups").EnumerateArray().Single(g => g.GetProperty("jenis").GetString() == "pengeluaran_rutin")
            .GetProperty("platforms").EnumerateArray().Should().BeEmpty();
    }

    [Fact]
    public async Task Grid_DefaultRangeIs13MonthsFromCurrentMonth_RangeValidation()
    {
        var client = await _factory.LoggedInClientAsync();

        var grid = await (await client.GetAsync("/api/plans/grid")).ReadJsonAsync();

        grid.GetProperty("months").GetArrayLength().Should().Be(13);
        grid.GetProperty("months")[0].GetString().Should().Be("2026-12");
        grid.GetProperty("months")[12].GetString().Should().Be("2027-12");
        (await client.GetAsync("/api/plans/grid?from=2026-01&to=2029-01")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.GetAsync("/api/plans/grid?from=2027-03&to=2027-01")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.GetAsync("/api/plans/grid?from=2026-01&to=2028-12")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Grid_SummaryRowsMatchRencanaEngine()
    {
        var client = await _factory.LoggedInClientAsync();
        await client.PutAsync("/api/settings", new
        {
            saldoAwal = 900_000, tanggalSaldoAwal = "2026-11-30", bulanMulaiRencana = "2026-12", gajiDefault = 0,
            tanggalBatasGaji = 25, targetTabunganPerBulan = 2_000_000, bufferMinimum = 400_000,
        });
        var gaji = await client.CreatePlatformAsync("Gaji", "pemasukan");
        var kos = await client.CreatePlatformAsync("Kos", "pengeluaran_rutin");
        var paylater = await client.CreatePlatformAsync("Paylater A", "cicilan_utang");
        await client.PutCellAsync(gaji, "2026-12", 9_100_000);
        await client.PutCellAsync(kos, "2026-12", 5_000_000);
        await client.PutCellAsync(kos, "2027-01", 2_300_000);
        await client.PutCellAsync(paylater, "2026-12", 2_450_000);
        await client.PostTransactionAsync(kos, "2026-12-01", 4_000_000);

        var summary = (await (await client.GetAsync("/api/plans/grid?from=2026-12&to=2027-02")).ReadJsonAsync()).GetProperty("summary");

        summary.GetArrayLength().Should().Be(3);
        var dec = summary[0];
        dec.GetProperty("bulan").GetString().Should().Be("2026-12");
        dec.GetProperty("masuk").GetInt64().Should().Be(9_100_000);
        dec.GetProperty("keluar").GetInt64().Should().Be(7_450_000);
        dec.GetProperty("saldo").GetInt64().Should().Be(900_000 + 1_650_000);
        dec.GetProperty("status").GetString().Should().Be("aman");
        dec.GetProperty("byJenis").GetProperty("pengeluaran_rutin").GetInt64().Should().Be(5_000_000);
        dec.GetProperty("selisihRealisasiRencana").GetProperty("keluar").GetInt64().Should().Be(4_000_000 - 7_450_000);
        var jan = summary[1];
        jan.GetProperty("saldo").GetInt64().Should().Be(900_000 + 1_650_000 - 2_300_000);
        jan.GetProperty("status").GetString().Should().Be("di_bawah_buffer");
        jan.GetProperty("selisihRealisasiRencana").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Grid_SummaryHasOneRowPerMonth_MonthsBeforePlanStartAreEmpty()
    {
        var client = await _factory.LoggedInClientAsync();
        await client.PutAsync("/api/settings", new
        {
            saldoAwal = 900_000, tanggalSaldoAwal = "2026-11-30", bulanMulaiRencana = "2026-12", gajiDefault = 0,
            tanggalBatasGaji = 25, targetTabunganPerBulan = 2_000_000, bufferMinimum = 400_000,
        });

        var grid = await (await client.GetAsync("/api/plans/grid?from=2026-11&to=2027-10")).ReadJsonAsync();

        var months = grid.GetProperty("months").EnumerateArray().Select(m => m.GetString()).ToList();
        var summary = grid.GetProperty("summary").EnumerateArray().ToList();
        months.Should().HaveCount(12);
        summary.Select(r => r.GetProperty("bulan").GetString()).Should().Equal(months);
        var before = summary[0];
        foreach (var field in new[] { "masuk", "keluar", "sisa", "saldo", "status", "byJenis", "selisihRealisasiRencana" })
        {
            before.GetProperty(field).ValueKind.Should().Be(JsonValueKind.Null, field);
        }

        summary[1].GetProperty("saldo").GetInt64().Should().Be(900_000);
    }

    [Fact]
    public async Task PutCell_Catatan_OmittedKeeps_NullOrEmptyClears()
    {
        var client = await _factory.LoggedInClientAsync();
        var kos = await client.CreatePlatformAsync("Kos", "pengeluaran_rutin");
        await client.PutAsync("/api/plans/cell", new { platformId = kos, bulan = "2026-12", nominal = 1_000_000, catatan = "awal" });

        async Task<string?> NoteAsync() => (await _factory.QueryAsync("select catatan from plan_items where platform_id = @p", ("p", kos)))
            .Single()["catatan"] as string;

        await client.PutAsync("/api/plans/cell", new { platformId = kos, bulan = "2026-12", nominal = 1_100_000 });
        (await NoteAsync()).Should().Be("awal");

        await client.PutAsync("/api/plans/cell", new { platformId = kos, bulan = "2026-12", nominal = 1_100_000, catatan = "" });
        (await NoteAsync()).Should().BeNull();

        await client.PutAsync("/api/plans/cell", new { platformId = kos, bulan = "2026-12", nominal = 1_100_000, catatan = "lagi" });
        await client.PutAsync("/api/plans/cell", new { platformId = kos, bulan = "2026-12", nominal = 1_100_000, catatan = (string?)null });
        (await NoteAsync()).Should().BeNull();
    }

    [Theory]
    [InlineData("/api/plans/cell", "bulan")]
    [InlineData("/api/plans/fill", "to")]
    public async Task MonthFarOutsideAllowedWindow_400_AndEngineStaysUp(string path, string field)
    {
        var client = await _factory.LoggedInClientAsync();
        var kos = await client.CreatePlatformAsync("Kos", "pengeluaran_rutin");
        var body = path.EndsWith("cell", StringComparison.Ordinal)
            ? (object)new { platformId = kos, bulan = "2207-01", nominal = 1_000 }
            : new { platformId = kos, from = "2026-12", to = "2207-01", nominal = 1_000, onlyEmpty = false };

        var response = path.EndsWith("cell", StringComparison.Ordinal) ? await client.PutAsync(path, body) : await client.PostAsync(path, body);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty(field, out _).Should().BeTrue();
        (await client.GetAsync("/api/dashboard")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/api/plans/grid?from=2207-01&to=2207-03")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task OtherUsersPlans_AreInvisible()
    {
        var owner = await _factory.LoggedInClientAsync();
        var other = await _factory.LoggedInClientAsync();
        var kos = await owner.CreatePlatformAsync("Kos", "pengeluaran_rutin");
        await owner.PutCellAsync(kos, "2026-12", 10);

        var grid = await (await other.GetAsync("/api/plans/grid?from=2026-12&to=2026-12")).ReadJsonAsync();

        grid.GetProperty("groups").EnumerateArray().Sum(g => g.GetProperty("platforms").GetArrayLength()).Should().Be(0);
        (await other.PostAsync("/api/plans/fill", new { platformId = kos, from = "2026-12", to = "2026-12", nominal = 1 })).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Unauthenticated_401()
    {
        await (await _factory.CreateClient().GetAsync("/api/plans/grid")).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }

    [Fact]
    public async Task Grid_DailyLinkMarker_PersistedOnly()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        static string?[] Markers(JsonElement grid) => grid.GetProperty("groups").EnumerateArray()
            .SelectMany(g => g.GetProperty("platforms").EnumerateArray())
            .Where(p => p.GetProperty("name").GetString() is "Biaya hidup" or "Pemasukan lain" or "Kos")
            .OrderBy(p => p.GetProperty("name").GetString(), StringComparer.Ordinal)
            .Select(p => p.GetProperty("dailyLink").GetString()).ToArray();

        await _factory.SetLinksAsync(seed.UserId, null, null);
        var before = await (await seed.Client.GetAsync("/api/plans/grid?from=2026-12&to=2027-01")).ReadJsonAsync();
        await _factory.SetLinksAsync(seed.UserId, seed.PlatformIds["Biaya hidup"], seed.PlatformIds["Pemasukan lain"]);
        var after = await (await seed.Client.GetAsync("/api/plans/grid?from=2026-12&to=2027-01")).ReadJsonAsync();

        Markers(before).Should().Equal(null, null, null);
        Markers(after).Should().Equal("expense", null, "income");
    }
}
