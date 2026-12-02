using System.Net;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Infrastructure.Seeding;
using Planner.TestSupport;

namespace Planner.IntegrationTests;

public sealed class ExportTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public ExportTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private static async Task<string> CsvTextAsync(HttpResponseMessage response)
    {
        var bytes = await response.Content.ReadAsByteArrayAsync();
        bytes.Take(3).Should().Equal(0xEF, 0xBB, 0xBF);
        return new UTF8Encoding(false).GetString(bytes, 3, bytes.Length - 3);
    }

    [Fact]
    public async Task Csv_BomHeaderAndFormulaEscaping()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var dec = new YearMonth(2026, 12);
        var day = new DateOnly(2026, 12, 1);
        await seed.AddTransactionAsync(_factory, "Kos", day, dec, 2_000_000, "=HYPERLINK(\"http://x\")");
        await seed.AddTransactionAsync(_factory, "Kos", day, dec, 1, "+62 811");
        await seed.AddTransactionAsync(_factory, "Kos", day, dec, 2, "-cmd");
        await seed.AddTransactionAsync(_factory, "Kos", day, dec, 3, "@SUM(A1)");
        await seed.AddTransactionAsync(_factory, "Kos", day, dec, 4, "a,b \"q\"\nline2");
        await seed.AddTransactionAsync(_factory, "Kos", day, dec, 5, null);

        var response = await seed.Client.GetAsync("/api/export/transactions.csv");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.ToString().Should().Be("text/csv; charset=utf-8");
        response.Content.Headers.ContentDisposition!.ToString().Should().Contain("attachment").And.Contain("transaksi-20261201.csv");
        var text = await CsvTextAsync(response);
        text.Should().StartWith("tanggal,bulan_anggaran,platform,jenis,nominal,keterangan\r\n");
        text.Should().EndWith("\r\n");
        text.Should().Contain("2026-12-01,2026-12,Kos,pengeluaran_rutin,2000000,\"'=HYPERLINK(\"\"http://x\"\")\"\r\n");
        text.Should().Contain(",1,'+62 811\r\n").And.Contain(",2,'-cmd\r\n").And.Contain(",3,'@SUM(A1)\r\n");
        text.Should().Contain(",4,\"a,b \"\"q\"\"\nline2\"\r\n");
        text.Should().Contain(",5,\r\n");
    }

    [Fact]
    public async Task Csv_PlatformNameStartingWithFormula_IsNeutralized()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        await seed.AddPlatformAsync(_factory, "=cmd|calc", Jenis.PengeluaranRutin);
        await seed.AddTransactionAsync(_factory, "=cmd|calc", new DateOnly(2026, 12, 1), new YearMonth(2026, 12), 9, null);

        var text = await CsvTextAsync(await seed.Client.GetAsync("/api/export/transactions.csv"));

        text.Should().Contain("2026-12-01,2026-12,'=cmd|calc,pengeluaran_rutin,9,");
    }

    [Fact]
    public async Task Csv_RangeFilterAndOwnership()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        await seed.AddTransactionAsync(_factory, "Kos", new DateOnly(2026, 11, 20), new YearMonth(2026, 11), 111, null);
        await seed.AddTransactionAsync(_factory, "Kos", new DateOnly(2026, 12, 2), new YearMonth(2026, 12), 222, null);
        await seed.AddTransactionAsync(_factory, "Kos", new DateOnly(2027, 1, 2), new YearMonth(2027, 1), 333, null);
        var other = await BudgetSeedData.CreateAsync(_factory);
        await other.AddTransactionAsync(_factory, "Kos", new DateOnly(2026, 12, 2), new YearMonth(2026, 12), 999, null);

        var text = await CsvTextAsync(await seed.Client.GetAsync("/api/export/transactions.csv?from=2026-12&to=2026-12"));

        text.Should().Contain(",222,").And.NotContain(",111,").And.NotContain(",333,").And.NotContain(",999,");
    }

    [Theory]
    [InlineData("from=2026-13")]
    [InlineData("from=2027-01&to=2026-12")]
    [InlineData("to=abc")]
    public async Task Csv_InvalidRange_400(string query)
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var response = await seed.Client.GetAsync($"/api/export/transactions.csv?{query}");

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    private async Task<BudgetSeedData> SeedWithAdjustmentAsync(string? catatan = "Cek ATM")
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        await _factory.WithDbAsync(seed.UserId, async db =>
        {
            db.BalanceAdjustments.Add(new BalanceAdjustment
            {
                UserId = seed.UserId, Tanggal = new DateOnly(2026, 12, 24), BulanAnggaran = new YearMonth(2026, 12),
                SaldoNyata = 11_550_000, SaldoTercatat = 11_800_000, Selisih = -250_000, Catatan = catatan, CreatedAt = TestClock.Start,
            });
            await db.SaveChangesAsync();
            return 0;
        });
        return seed;
    }

    [Fact]
    public async Task BalanceAdjustmentsCsv_HeaderAndRow()
    {
        var seed = await SeedWithAdjustmentAsync();

        var response = await seed.Client.GetAsync("/api/export/balance-adjustments.csv");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentDisposition!.ToString().Should().Contain("penyesuaian-saldo-20261201.csv");
        var lines = (await CsvTextAsync(response)).Split("\r\n");
        lines[0].Should().Be("tanggal,bulan_anggaran,saldo_nyata,saldo_tercatat,selisih,catatan");
        lines[1].Should().Be("2026-12-24,2026-12,11550000,11800000,-250000,Cek ATM");
        var filtered = await CsvTextAsync(await seed.Client.GetAsync("/api/export/balance-adjustments.csv?from=2027-01"));
        filtered.Should().Be("tanggal,bulan_anggaran,saldo_nyata,saldo_tercatat,selisih,catatan\r\n");
    }

    [Fact]
    public async Task BalanceAdjustmentsCsv_QuotesSemicolonCells()
    {
        var seed = await SeedWithAdjustmentAsync("a;=1+1");

        var text = await CsvTextAsync(await seed.Client.GetAsync("/api/export/balance-adjustments.csv"));

        text.Should().Contain(",-250000,\"a;=1+1\"\r\n");
    }

    [Fact]
    public async Task Workbook_HasPenyesuaianSaldoSheet()
    {
        var seed = await SeedWithAdjustmentAsync();

        var response = await seed.Client.GetAsync("/api/export/workbook.xlsx?mode=proyeksi");

        using var workbook = new XLWorkbook(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));
        var sheet = workbook.Worksheet("Penyesuaian Saldo");
        sheet.Cell(1, 5).GetString().Should().Be("Selisih");
        sheet.Cell(2, 5).GetDouble().Should().Be(-250_000);
        sheet.Cell(2, 6).GetString().Should().Be("Cek ATM");
    }

    [Fact]
    public async Task Backup_ContainsBalanceAdjustments()
    {
        var seed = await SeedWithAdjustmentAsync();

        var backup = await (await seed.Client.GetAsync("/api/export/backup.json")).ReadJsonAsync();

        var item = backup.GetProperty("balance_adjustments")[0];
        item.GetProperty("selisih").GetInt64().Should().Be(-250_000);
        item.GetProperty("saldo_tercatat").GetInt64().Should().Be(11_800_000);
        item.GetProperty("bulan_anggaran").GetString().Should().Be("2026-12");
    }

    [Fact]
    public async Task AiMarkdown_IncludesPenyesuaianSaldoSection()
    {
        var seed = await SeedWithAdjustmentAsync();
        var empty = await BudgetSeedData.CreateAsync(_factory);

        var text = await (await seed.Client.GetAsync("/api/export/ai-context.md")).Content.ReadAsStringAsync();
        var emptyText = await (await empty.Client.GetAsync("/api/export/ai-context.md")).Content.ReadAsStringAsync();

        text.Should().Contain("## Penyesuaian Saldo").And.Contain("250.000").And.Contain("Cek ATM")
            .And.Contain("Saldo dan Sisa sudah termasuk penyesuaian saldo.");
        emptyText.Should().Contain("## Penyesuaian Saldo").And.Contain("_Belum ada penyesuaian._");
    }

    [Fact]
    public async Task Workbook_HasSummaryAndRencanaSheets_Jan2027SaldoMinus()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var response = await seed.Client.GetAsync("/api/export/workbook.xlsx?mode=proyeksi");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        response.Content.Headers.ContentDisposition!.ToString().Should().Contain("planner-20261201.xlsx");
        using var workbook = new XLWorkbook(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));
        workbook.Worksheets.Select(w => w.Name).Should().Equal("Summary", "Rencana", "Penyesuaian Saldo");

        var summary = workbook.Worksheet("Summary");
        summary.Cell(1, 1).GetString().Should().Be("Bulan");
        summary.Cell(1, 5).GetString().Should().Be("Total Saldo");
        var jan = summary.RowsUsed().Single(r => r.Cell(1).GetString() == "2027-01");
        jan.Cell(5).GetDouble().Should().Be(ExampleData.Jan2027.Saldo);
        jan.Cell(5).Style.NumberFormat.Format.Should().Be("#,##0");
        jan.Cell(6).GetString().Should().Be("MINUS");
        summary.RowsUsed().Count().Should().Be(ExampleData.Rencana.Count + 1);

        var rencana = workbook.Worksheet("Rencana");
        rencana.Cell(1, 3).GetString().Should().Be("2026-12");
        var lastColumn = rencana.LastColumnUsed()!.ColumnNumber();
        rencana.Cell(1, lastColumn).GetString().Should().Be("Total");
        var paylater = rencana.RowsUsed().Single(r => r.Cell(2).GetString() == "Paylater A");
        paylater.Cell(1).GetString().Should().Be("Cicilan Utang");
        paylater.Cell(3).GetDouble().Should().Be(2_450_000);
        Enumerable.Range(3, lastColumn - 3).Sum(c => paylater.Cell(c).GetDouble()).Should().Be(paylater.Cell(lastColumn).GetDouble());
        rencana.RowsUsed().Select(r => r.Cell(2).GetString()).Should().NotContain("Pinjol J");
    }

    [Fact]
    public async Task Workbook_ArchivedPlatformStillCounted()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        await seed.ArchiveAsync(_factory, "Kartu Kredit B");

        var response = await seed.Client.GetAsync("/api/export/workbook.xlsx?mode=rencana");

        using var workbook = new XLWorkbook(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));
        var dec = workbook.Worksheet("Summary").RowsUsed().Single(r => r.Cell(1).GetString() == "2026-12");
        dec.Cell(3).GetDouble().Should().Be(ExampleData.Dec2026.Keluar);
        workbook.Worksheet("Rencana").RowsUsed().Select(r => r.Cell(2).GetString()).Should().Contain("Kartu Kredit B");
    }

    [Fact]
    public async Task Workbook_InvalidMode_400_And_Unauthenticated_401()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        await (await seed.Client.GetAsync("/api/export/workbook.xlsx?mode=zzz")).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await (await _factory.CreateClient().GetAsync("/api/export/workbook.xlsx")).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        await (await _factory.CreateClient().GetAsync("/api/export/backup.json")).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        await (await _factory.CreateClient().GetAsync("/api/export/transactions.csv")).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }

    [Fact]
    public async Task Backup_UsesSeedFormat_ManualPlansOnly_NoSecrets()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        await seed.AddTransactionAsync(_factory, "Paylater A", new DateOnly(2026, 12, 1), new YearMonth(2026, 12), 2_000_000, "cicil");
        await seed.MarkPaidAsync(_factory, "Kos", new YearMonth(2026, 12));
        await seed.Client.PostAsync("/api/scenarios", new
        {
            nama = "Opsi",
            input = new { excludeLoanIds = new[] { seed.Loan1Id } },
        });

        var response = await seed.Client.GetAsync("/api/export/backup.json");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentDisposition!.ToString().Should().Contain("backup-planner-20261201.json");
        var raw = await response.Content.ReadAsStringAsync();
        raw.ToLowerInvariant().Should().NotContain("password").And.NotContain("hash");
        var body = JsonDocument.Parse(raw).RootElement;

        body.GetProperty("version").GetInt32().Should().Be(1);
        body.GetProperty("user").EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("email", "name");
        var settings = body.GetProperty("settings");
        settings.GetProperty("saldo_awal").GetInt64().Should().Be(ExampleData.SaldoAwal);
        settings.GetProperty("tanggal_saldo_awal").GetString().Should().Be("2026-11-30");
        settings.GetProperty("bulan_mulai_rencana").GetString().Should().Be("2026-12");
        settings.GetProperty("target_tabungan_per_bulan").GetInt64().Should().Be(ExampleData.Target);
        settings.GetProperty("buffer_minimum").GetInt64().Should().Be(ExampleData.Buffer);
        settings.GetProperty("gaji_default").GetInt64().Should().Be(ExampleData.GajiDefault);
        settings.GetProperty("tanggal_batas_gaji").GetInt32().Should().Be(25);

        var platforms = body.GetProperty("platforms").EnumerateArray().ToList();
        platforms.Should().HaveCount(ExampleData.Counts.GetProperty("platforms").GetInt32());
        platforms.Count(p => p.GetProperty("is_active").GetBoolean()).Should().Be(ExampleData.Counts.GetProperty("platformsActive").GetInt32());
        platforms.Single(p => p.GetProperty("name").GetString() == "Biaya hidup").GetProperty("aliases")[0].GetString().Should().Be("Needs");
        platforms.Single(p => p.GetProperty("name").GetString() == "Kos").GetProperty("jenis").GetString().Should().Be("pengeluaran_rutin");

        var loans = body.GetProperty("loans").EnumerateArray().ToList();
        loans.Should().HaveCount(2);
        loans.ForEach(l => Guid.TryParse(l.GetProperty("id").GetString(), out _).Should().BeTrue());
        var loan1 = loans.Single(l => l.GetProperty("nama").GetString() == "Pinjaman Bank H");
        loan1.GetProperty("tipe").GetString().Should().Be("institusi");
        loan1.GetProperty("status").GetString().Should().Be("aktif");
        loan1.GetProperty("platform_cair").GetString().Should().Be("Pinjaman cair");
        loan1.GetProperty("platform_cicilan").GetString().Should().Be("Pinjaman Bank H");
        loan1.GetProperty("cicilan").GetInt64().Should().Be(ExampleData.Loan1Cicilan);
        loan1.GetProperty("tenor_bulan").GetInt32().Should().Be(12);
        loan1.GetProperty("bulan_cicilan_pertama").GetString().Should().Be("2027-01");
        var loan2 = loans.Single(l => l.GetProperty("nama").GetString() == "Pinjam ke teman");
        loan2.GetProperty("status").GetString().Should().Be("rencana");
        loan2.GetProperty("total_kembali").GetInt64().Should().Be(ExampleData.Loan2TotalKembali);
        loan2.GetProperty("jadwal_kembali")[0].GetProperty("bulan").GetString().Should().Be("2027-02");
        loan2.GetProperty("jadwal_kembali")[0].GetProperty("nominal").GetInt64().Should().Be(ExampleData.Loan2TotalKembali);

        var plans = body.GetProperty("plans");
        plans.EnumerateObject().Sum(p => p.Value.EnumerateObject().Count()).Should().Be(ExampleData.Counts.GetProperty("manualPlanItems").GetInt32());
        plans.TryGetProperty("Pinjaman cair", out _).Should().BeFalse();
        plans.GetProperty("Paylater A").GetProperty("2026-12").GetInt64().Should().Be(2_450_000);

        var transactions = body.GetProperty("transactions");
        transactions.GetArrayLength().Should().Be(1);
        transactions[0].GetProperty("platform").GetString().Should().Be("Paylater A");
        transactions[0].GetProperty("tanggal").GetString().Should().Be("2026-12-01");
        transactions[0].GetProperty("bulan_anggaran").GetString().Should().Be("2026-12");
        transactions[0].GetProperty("nominal").GetInt64().Should().Be(2_000_000);
        transactions[0].GetProperty("keterangan").GetString().Should().Be("cicil");
        Guid.TryParse(transactions[0].GetProperty("id").GetString(), out _).Should().BeTrue();

        var adjustments = body.GetProperty("bill_adjustments");
        adjustments.GetArrayLength().Should().Be(1);
        adjustments[0].GetProperty("platform").GetString().Should().Be("Kos");
        adjustments[0].GetProperty("bulan").GetString().Should().Be("2026-12");

        var scenarios = body.GetProperty("scenarios");
        scenarios.GetArrayLength().Should().Be(1);
        scenarios[0].GetProperty("nama").GetString().Should().Be("Opsi");
        scenarios[0].GetProperty("input").GetProperty("excludeLoanIds")[0].GetGuid().Should().Be(seed.Loan1Id);

        var legacy = body.GetProperty("legacy");
        legacy.EnumerateObject().Should().HaveCount(ExampleData.Counts.GetProperty("legacyMonths").GetInt32());
        var first = ExampleData.Expected.GetProperty("legacy")[0];
        var jun = legacy.GetProperty(first.GetProperty("bulan").GetString()!);
        jun.GetProperty("status").GetString().Should().Be("lunas");
        jun.GetProperty("pendapatan_bersih").GetInt64().Should().Be(first.GetProperty("pendapatanBersih").GetInt64());
        jun.GetProperty("pendapatan_rumus").ValueKind.Should().Be(JsonValueKind.Null);
        jun.GetProperty("needs").ValueKind.Should().Be(JsonValueKind.Null);
        jun.GetProperty("total_cicilan").GetInt64().Should().Be(first.GetProperty("totalCicilan").GetInt64());
        jun.GetProperty("cicilan").GetProperty("Pinjol J").GetInt64().Should().Be(1_200_000);
        legacy.GetProperty("2026-09").GetProperty("cicilan").GetProperty("Pinjol C").GetInt64().Should().Be(1_500_000);
    }

    [Fact]
    public async Task Backup_RoundTrip_DailyTablesAndEntryCategories()
    {
        var source = await BudgetSeedData.CreateAsync(_factory);
        var expense = source.PlatformIds["Biaya hidup"];
        await source.AddTransactionAsync(_factory, "Biaya hidup", new DateOnly(2026, 12, 3), new YearMonth(2026, 12), 45_000, "Makan siang");
        await _factory.WithDbAsync(source.UserId, async db =>
        {
            var now = TestClock.Start;
            var makan = new DailyCategory
            {
                UserId = source.UserId, Kind = DailyKind.Expense, Name = "Makan", NameNormalized = "makan", Icon = "utensils", Warna = "#F97316",
                SortOrder = 1, CreatedAt = now, UpdatedAt = now,
            };
            var lama = new DailyCategory
            {
                UserId = source.UserId, Kind = DailyKind.Expense, Name = "Lama", NameNormalized = "lama", Icon = "coffee", Warna = "#112233",
                SortOrder = 2, IsArchived = true, CreatedAt = now, UpdatedAt = now,
            };
            db.DailyCategories.AddRange(makan, lama);
            db.DailyCategoryBudgets.Add(new DailyCategoryBudget { UserId = source.UserId, CategoryId = makan.Id, Bulan = new YearMonth(2026, 12), Nominal = 1_200_000 });
            await db.SaveChangesAsync();
            var tx = await db.Transactions.FirstAsync(t => t.PlatformId == expense);
            tx.DailyCategoryId = makan.Id;
            await db.SaveChangesAsync();
            return 0;
        });
        await _factory.SetDailyLinkAsync(source.UserId, DailyKind.Expense, expense);
        await _factory.SetDailyLinkAsync(source.UserId, DailyKind.Income, source.PlatformIds["Pemasukan lain"]);
        var backup = await (await source.Client.GetAsync("/api/export/backup.json")).Content.ReadAsStringAsync();

        await using var fresh = new ApiFactory(await PostgresFixture.CreateDatabaseAsync());
        fresh.Clock.Set(TestClock.Start);
        var email = $"{Guid.NewGuid():N}@planner.test";
        using (var scope = fresh.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<SeedImporter>()
                .ImportAsync(SeedDocument.Parse(backup), email, ApiFactory.DefaultPassword, null, false, CancellationToken.None);
        }

        var restored = fresh.CreateClient();
        (await restored.LoginAsync(email, ApiFactory.DefaultPassword)).EnsureSuccessStatusCode();
        var again = await (await restored.GetAsync("/api/export/backup.json")).Content.ReadAsStringAsync();

        using var first = JsonDocument.Parse(backup);
        using var second = JsonDocument.Parse(again);
        first.RootElement.GetProperty("daily_categories").GetArrayLength().Should().Be(2);
        first.RootElement.GetProperty("daily_budgets").GetArrayLength().Should().Be(1);
        foreach (var key in new[] { "daily_categories", "daily_budgets" })
        {
            second.RootElement.GetProperty(key).GetRawText().Should().Be(first.RootElement.GetProperty(key).GetRawText(), key);
        }

        var tx = second.RootElement.GetProperty("transactions").EnumerateArray().Single(t => t.TryGetProperty("daily_category", out _));
        tx.GetProperty("daily_category").GetString().Should().Be("Makan");
        tx.GetProperty("daily_kind").GetString().Should().Be("expense");
        var settings = second.RootElement.GetProperty("settings");
        settings.GetProperty("daily_expense_platform").GetString().Should().Be("Biaya hidup");
        settings.GetProperty("daily_income_platform").GetString().Should().Be("Pemasukan lain");
    }

    [Fact]
    public async Task Backup_IsPerUser()
    {
        var owner = await BudgetSeedData.CreateAsync(_factory);
        await owner.AddTransactionAsync(_factory, "Kos", new DateOnly(2026, 12, 1), new YearMonth(2026, 12), 777, null);
        var other = await _factory.LoggedInClientAsync();

        var body = await (await other.GetAsync("/api/export/backup.json")).ReadJsonAsync();

        body.GetProperty("platforms").GetArrayLength().Should().Be(0);
        body.GetProperty("transactions").GetArrayLength().Should().Be(0);
        body.GetProperty("legacy").EnumerateObject().Should().BeEmpty();
    }

    [Fact]
    public async Task Backup_RoundTrip_ReimportGivesSameSummary()
    {
        var source = await BudgetSeedData.CreateAsync(_factory);
        await source.AddTransactionAsync(_factory, "Paylater A", new DateOnly(2026, 12, 1), new YearMonth(2026, 12), 2_000_000, "cicil");
        await source.AddTransactionAsync(_factory, "Gaji", new DateOnly(2026, 12, 1), new YearMonth(2026, 12), 100_000);
        await source.MarkPaidAsync(_factory, "Kos", new YearMonth(2026, 12));
        var backup = await (await source.Client.GetAsync("/api/export/backup.json")).Content.ReadAsStringAsync();

        // Restore targets a fresh database: the importer reuses the backup's loan and transaction ids as primary keys.
        await using var fresh = new ApiFactory(await PostgresFixture.CreateDatabaseAsync());
        fresh.Clock.Set(TestClock.Start);
        var email = $"{Guid.NewGuid():N}@planner.test";
        using (var scope = fresh.Services.CreateScope())
        {
            var report = await scope.ServiceProvider.GetRequiredService<SeedImporter>()
                .ImportAsync(SeedDocument.Parse(backup), email, ApiFactory.DefaultPassword, null, false, CancellationToken.None);
            report.Platforms.Should().Be(ExampleData.Counts.GetProperty("platforms").GetInt32());
            report.PlanItems.Should().Be(ExampleData.Counts.GetProperty("planItems").GetInt32());
            report.Loans.Should().Be(2);
            report.LegacyMonths.Should().Be(ExampleData.Counts.GetProperty("legacyMonths").GetInt32());
            report.Transactions.Should().Be(2);
        }

        var restored = fresh.CreateClient();
        (await restored.LoginAsync(email, ApiFactory.DefaultPassword)).StatusCode.Should().Be(HttpStatusCode.OK);
        foreach (var path in new[] { "/api/summary?mode=rencana", "/api/summary?mode=realisasi", "/api/summary?mode=proyeksi", "/api/history" })
        {
            var expected = (await (await source.Client.GetAsync(path)).ReadJsonAsync()).GetRawText();
            var actual = (await (await restored.GetAsync(path)).ReadJsonAsync()).GetRawText();
            if (path.StartsWith("/api/history", StringComparison.Ordinal))
            {
                Normalize(actual).Should().Be(Normalize(expected), path);
            }
            else
            {
                actual.Should().Be(expected, path);
            }
        }

        var dashboard = await (await restored.GetAsync("/api/dashboard")).ReadJsonAsync();
        dashboard.GetProperty("saldoSekarang").GetInt64().Should().Be(ExampleData.SaldoAwal + 100_000 - 2_000_000);
        dashboard.GetProperty("tagihan").GetProperty("lunas").GetInt32().Should().Be(1);
    }

    // History items carry per-user platform ids; only names and amounts must survive a restore.
    private static string Normalize(string json) =>
        System.Text.RegularExpressions.Regex.Replace(json, "\"platformId\":\"[0-9a-f-]+\",?", "");

    [Fact]
    public async Task Backup_IncludesSavings()
    {
        var client = await _factory.LoggedInClientAsync();
        (await client.PutAsync("/api/settings", new
        {
            saldoAwal = 0, tanggalSaldoAwal = "2026-11-30", bulanMulaiRencana = "2026-12", gajiDefault = 0,
            tanggalBatasGaji = 25, targetTabunganPerBulan = 0, bufferMinimum = 0, saldoAwalTabungan = 300_000,
        })).StatusCode.Should().Be(HttpStatusCode.OK);
        await client.PutAsync("/api/savings/plan", new { bulan = "2026-12", nominal = 500_000 });
        (await client.PostAsync("/api/savings/entries", new { tanggal = "2026-12-01", tipe = "setor", nominal = 100_000 }))
            .StatusCode.Should().Be(HttpStatusCode.Created);
        (await client.PostAsync("/api/savings/plan-checks", new { bulan = "2026-12" })).StatusCode.Should().Be(HttpStatusCode.Created);

        var backup = await (await client.GetAsync("/api/export/backup.json")).ReadJsonAsync();

        backup.GetProperty("savings_entries").GetArrayLength().Should().Be(2);
        backup.GetProperty("savings_entries")[0].GetProperty("tipe").GetString().Should().Be("setor");
        backup.GetProperty("savings_plans")[0].GetProperty("nominal").GetInt64().Should().Be(500_000);
        backup.GetProperty("plan_checks").GetArrayLength().Should().Be(1);
        backup.GetProperty("settings").GetProperty("saldo_awal_tabungan").GetInt64().Should().Be(300_000);
    }

    [Fact]
    public async Task Backup_IncludesOwnJoinPlanEntries()
    {
        _factory.Clock.Set(JoinPlanSeed.Today);
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        await _factory.AddMemberAsync(plan, budi.Id);
        await ani.Client.EntryAsync(plan, "setor", 1_500_000, "Gaji Desember");
        await budi.Client.EntryAsync(plan, "setor", 2_000_000, "Bonus");

        var response = await budi.Client.GetAsync("/api/export/backup.json");

        var text = await response.Content.ReadAsStringAsync();
        var entries = (await response.ReadJsonAsync()).GetProperty("join_plan_entries").EnumerateArray().ToList();
        entries.Should().HaveCount(1);
        entries[0].GetProperty("join_plan_nama").GetString().Should().Be("Liburan Bali");
        entries[0].GetProperty("nominal").GetInt64().Should().Be(2_000_000);
        entries[0].GetProperty("sistem").GetBoolean().Should().BeFalse();
        text.Should().NotContain("Gaji Desember").And.NotContain(ani.Id.ToString()).And.NotContain(plan.ToString()).And.NotContain("member_id").And.NotContain("user_id");
    }
}
