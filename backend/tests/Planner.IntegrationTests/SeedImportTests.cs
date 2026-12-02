using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Planner.Infrastructure.Seeding;

using Planner.TestSupport;

namespace Planner.IntegrationTests;

public sealed class SeedImportTests : IClassFixture<ApiFixture>
{
    private const string Password = "seed-password-123";
    private readonly ApiFactory _factory;

    public SeedImportTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private static string SeedPath() => ExampleData.SeedPath;

    private static string NewEmail() => $"{Guid.NewGuid():N}@planner.test";

    private async Task<SeedReport> ImportAsync(SeedDocument doc, string email, string password = Password, bool reset = false)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<SeedImporter>().ImportAsync(doc, email, password, null, reset, CancellationToken.None);
    }

    private static SeedDocument SeedDoc() => SeedDocument.Parse(File.ReadAllText(SeedPath()));

    private async Task<Guid> UserIdAsync(string email) =>
        (Guid)(await _factory.QueryAsync("select id from users where email_normalized = @e", ("e", email.ToLowerInvariant()))).Single()["id"]!;

    private async Task<long> ScalarAsync(string sql, Guid userId) =>
        Convert.ToInt64((await _factory.QueryAsync(sql, sql.Contains("@u") ? [("u", userId)] : [])).Single().Values.Single());

    [Fact]
    public async Task Import_Twice_IsIdempotent()
    {
        var email = NewEmail();
        var doc = SeedDoc();

        var first = await ImportAsync(doc, email);
        var userId = await UserIdAsync(email);
        var sums = async () => (
            await ScalarAsync("select coalesce(sum(nominal),0) from plan_items where user_id = @u", userId),
            await ScalarAsync("select coalesce(sum(nominal),0) from legacy_items where user_id = @u", userId));
        var firstSums = await sums();
        var second = await ImportAsync(doc, email);

        var counts = ExampleData.Counts;
        first.Should().Be(new SeedReport(
            counts.GetProperty("platforms").GetInt32(), counts.GetProperty("planItems").GetInt32(), 2,
            counts.GetProperty("legacyMonths").GetInt32(), counts.GetProperty("legacyItems").GetInt32(), 0));
        second.Should().Be(first);
        (await sums()).Should().Be(firstSums);
        (await ScalarAsync("select count(*) from platforms where user_id = @u and is_active", userId)).Should().Be(ExampleData.Counts.GetProperty("platformsActive").GetInt32());
        (await ScalarAsync("select count(*) from platforms where user_id = @u and not is_active", userId)).Should().Be(ExampleData.Counts.GetProperty("platformsInactive").GetInt32());
        (await ScalarAsync("select count(*) from plan_items where user_id = @u and loan_id is null", userId)).Should().Be(ExampleData.Counts.GetProperty("manualPlanItems").GetInt32());
        (await ScalarAsync("select count(*) from plan_items where user_id = @u and loan_id is not null", userId)).Should().Be(ExampleData.Counts.GetProperty("loanPlanItems").GetInt32());
        (await ScalarAsync("select count(*) from users where id = @u", userId)).Should().Be(1);
        var loans = await _factory.QueryAsync("select seed_key, status from loans where user_id = @u order by seed_key", ("u", userId));
        loans.Select(l => $"{l["seed_key"]}:{l["status"]}").Should().Equal("loan-1:aktif", "loan-2:rencana");
        (await ScalarAsync("select count(*) from plan_items p join loans l on l.id = p.loan_id where p.user_id = @u and l.seed_key = 'loan-2'", userId)).Should().Be(0);
    }

    [Fact]
    public async Task ExampleSeed_ImportsDailyCategoriesBudgetsLinks()
    {
        var email = NewEmail();
        await ImportAsync(SeedDoc(), email);
        await ImportAsync(SeedDoc(), email);
        var userId = await UserIdAsync(email);

        (await ScalarAsync("select count(*) from daily_categories where user_id = @u", userId)).Should().Be(8);
        (await ScalarAsync("select count(*) from daily_categories where user_id = @u and kind = 'expense'", userId)).Should().Be(6);
        (await ScalarAsync("select count(*) from daily_category_budgets where user_id = @u", userId)).Should().Be(2);
        var budgets = await _factory.QueryAsync(
            "select c.name, b.bulan, b.nominal from daily_category_budgets b join daily_categories c on c.id = b.category_id where b.user_id = @u order by c.name",
            ("u", userId));
        budgets.Select(b => $"{b["name"]}:{b["nominal"]}").Should().Equal("Makan:1200000", "Transport:300000");
        var links = (await _factory.QueryAsync(
            "select pe.name as expense, pi.name as income from settings s " +
            "join platforms pe on pe.id = s.daily_expense_platform_id join platforms pi on pi.id = s.daily_income_platform_id where s.user_id = @u",
            ("u", userId))).Single();
        links["expense"].Should().Be("Biaya hidup");
        links["income"].Should().Be("Pemasukan lain");
    }

    [Fact]
    public async Task DailySeedKeys_Invalid_Throw_AndOldSeedWithoutKeysImports()
    {
        var doc = SeedDoc();
        var badLink = doc with { Settings = doc.Settings! with { DailyExpensePlatform = "Tidak ada" } };
        var badIcon = doc with { DailyCategories = [new SeedDailyCategory("expense", "X", "bukan-ikon", "#112233", 1, false)] };
        var badBudget = doc with { DailyBudgets = [new SeedDailyBudget("Tidak ada", "expense", "2026-12", 1000)] };
        var badTx = doc with { Transactions = [new SeedTransaction(null, "2026-12-01", null, "Biaya hidup", 1000, null, "Tidak ada", "expense")] };
        var legacyDoc = doc with { Settings = doc.Settings! with { DailyExpensePlatform = null, DailyIncomePlatform = null }, DailyCategories = null, DailyBudgets = null };

        foreach (var bad in new[] { badLink, badIcon, badBudget, badTx })
        {
            await FluentActions.Awaiting(() => ImportAsync(bad, NewEmail())).Should().ThrowAsync<SeedException>();
        }

        var email = NewEmail();
        await ImportAsync(legacyDoc, email);
        var userId = await UserIdAsync(email);
        (await ScalarAsync("select count(*) from daily_categories where user_id = @u", userId)).Should().Be(0);
    }

    [Fact]
    public async Task DailyImport_RejectsIncomeBudget_UnlinkedPlatformEntry_OversizedBudget_HiddenName_TooManyCategories()
    {
        var doc = SeedDoc();
        var incomeCategory = doc.DailyCategories!.First(c => c.Kind == "income");
        var expenseCategory = doc.DailyCategories!.First(c => c.Kind == "expense");
        var incomeBudget = doc with { DailyBudgets = [new SeedDailyBudget(incomeCategory.Name, "income", "2026-12", 1000)] };
        var hugeBudget = doc with { DailyBudgets = [new SeedDailyBudget(expenseCategory.Name, "expense", "2026-12", 1_000_000_000_001)] };
        var unlinkedEntry = doc with
        {
            Transactions = [new SeedTransaction(null, "2026-12-01", null, "Kos", 1000, null, expenseCategory.Name, "expense")],
        };
        var hiddenName = doc with { DailyCategories = [expenseCategory with { Name = "Ma​kan baru" }] };
        var tooMany = doc with
        {
            DailyCategories = Enumerable.Range(1, 51).Select(i => expenseCategory with { Name = $"Kategori {i}", SortOrder = i }).ToList(),
        };

        foreach (var bad in new[] { incomeBudget, hugeBudget, unlinkedEntry, hiddenName, tooMany })
        {
            await FluentActions.Awaiting(() => ImportAsync(bad, NewEmail())).Should().ThrowAsync<SeedException>();
        }
    }

    [Fact]
    public async Task DailyImport_NewCategoryWithoutSortOrder_GetsNextOrderOfItsKind()
    {
        var doc = SeedDoc();
        var template = doc.DailyCategories!.First(c => c.Kind == "expense");
        var email = NewEmail();
        var first = doc with
        {
            DailyBudgets = null,
            Transactions = [],
            DailyCategories = [template with { Name = "Satu", SortOrder = 3 }],
        };
        await ImportAsync(first, email);
        await ImportAsync(first with { DailyCategories = [template with { Name = "Satu", SortOrder = 3 }, template with { Name = "Dua", SortOrder = null }] }, email);
        var userId = await UserIdAsync(email);

        var order = await _factory.QueryAsync("select name, sort_order from daily_categories where user_id = @u order by name", ("u", userId));

        order.Select(r => $"{r["name"]}:{r["sort_order"]}").Should().Equal("Dua:4", "Satu:3");
    }

    [Fact]
    public async Task Legacy_AliasMapping()
    {
        var email = NewEmail();
        await ImportAsync(SeedDoc(), email);
        var userId = await UserIdAsync(email);

        async Task<long> ItemAsync(string bulan, string platform) => Convert.ToInt64((await _factory.QueryAsync(
            "select i.nominal from legacy_items i join legacy_months m on m.id = i.legacy_month_id join platforms p on p.id = i.platform_id " +
            "where i.user_id = @u and m.bulan = @b and p.name = @p",
            ("u", userId), ("b", DateOnly.Parse(bulan + "-01")), ("p", platform))).Single()["nominal"]);

        (await ItemAsync("2026-09", "Pinjol C")).Should().Be(1_500_000);
        (await _factory.QueryAsync("select 1 from platforms where user_id = @u and name = 'PinjolC'", ("u", userId))).Should().BeEmpty();
        (await _factory.QueryAsync(
            "select 1 from legacy_items i join platforms p on p.id = i.platform_id where i.user_id = @u and p.name = 'Paylater D'", ("u", userId)))
            .Should().NotBeEmpty();
        var mismatches = await _factory.QueryAsync(
            "select m.bulan from legacy_months m where m.user_id = @u and m.total_cicilan <> (select coalesce(sum(nominal),0) from legacy_items i where i.legacy_month_id = m.id)",
            ("u", userId));
        mismatches.Should().BeEmpty();
        (await ScalarAsync("select total_cicilan from legacy_months where user_id = @u and bulan = '2026-06-01'", userId)).Should().Be(ExampleData.Expected.GetProperty("legacy")[0].GetProperty("totalCicilan").GetInt64());
    }

    [Fact]
    public async Task SeededData_RencanaGridMatchesExpectedTable()
    {
        var email = NewEmail();
        await ImportAsync(SeedDoc(), email);
        var client = _factory.CreateClient();
        (await client.LoginAsync(email, Password)).StatusCode.Should().Be(HttpStatusCode.OK);

        var summary = (await (await client.GetAsync("/api/plans/grid?from=2026-12&to=2027-12")).ReadJsonAsync()).GetProperty("summary");

        summary.GetArrayLength().Should().Be(ExampleData.Rencana.Count);
        summary[0].GetProperty("saldo").GetInt64().Should().Be(ExampleData.Dec2026.Saldo);
        summary[1].GetProperty("saldo").GetInt64().Should().Be(ExampleData.Jan2027.Saldo);
        summary[1].GetProperty("status").GetString().Should().Be("minus");
        summary[summary.GetArrayLength() - 1].GetProperty("saldo").GetInt64().Should().Be(ExampleData.Rencana[^1].Saldo);
    }

    [Fact]
    public async Task PasswordFromEnv_Argon2id()
    {
        var email = NewEmail();
        var env = new Dictionary<string, string> { [SeedCli.EmailVariable] = email, [SeedCli.PasswordVariable] = Password, [SeedCli.NameVariable] = "Pemilik Contoh" };

        var exit = await SeedCli.RunAsync(["--file", SeedPath()], _factory.Services, k => env.GetValueOrDefault(k));

        exit.Should().Be(0);
        var user = (await _factory.QueryAsync("select password_hash, name from users where email_normalized = @e", ("e", email.ToLowerInvariant()))).Single();
        ((string)user["password_hash"]!).Should().StartWith("$argon2id$v=19$");
        user["name"].Should().Be("Pemilik Contoh");
        (await _factory.CreateClient().LoginAsync(email, Password)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _factory.CreateClient().LoginAsync(email, "other-password-1")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        env[SeedCli.PasswordVariable] = "changed-password-1";
        (await SeedCli.RunAsync(["--file", SeedPath()], _factory.Services, k => env.GetValueOrDefault(k))).Should().Be(0);
        (await _factory.CreateClient().LoginAsync(email, Password)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await SeedCli.RunAsync(["--file", SeedPath(), "--reset-password"], _factory.Services, k => env.GetValueOrDefault(k))).Should().Be(0);
        (await _factory.CreateClient().LoginAsync(email, "changed-password-1")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task MissingEnv_ExitCode2_InvalidFile_ExitCode1()
    {
        var email = NewEmail();
        (await SeedCli.RunAsync(["--file", SeedPath()], _factory.Services, _ => null)).Should().Be(2);
        (await SeedCli.RunAsync(["--file", SeedPath()], _factory.Services, k => k == SeedCli.EmailVariable ? email : null)).Should().Be(2);

        string? Env(string key) => key == SeedCli.EmailVariable ? email : key == SeedCli.PasswordVariable ? Password : null;
        var broken = Path.GetTempFileName();
        await File.WriteAllTextAsync(broken, "{ not json");
        (await SeedCli.RunAsync(["--file", broken], _factory.Services, Env)).Should().Be(1);
        (await SeedCli.RunAsync(["--file", Path.Combine(Path.GetTempPath(), "tidak-ada.json")], _factory.Services, Env)).Should().Be(1);
        (await SeedCli.RunAsync([], _factory.Services, Env)).Should().Be(1);
        File.Delete(broken);
        (await _factory.QueryAsync("select 1 from users where email_normalized = @e", ("e", email.ToLowerInvariant()))).Should().BeEmpty();
    }

    [Fact]
    public async Task InvalidData_IsRejected_AndNothingIsPersisted()
    {
        var email = NewEmail();
        var json = File.ReadAllText(SeedPath()).Replace("\"Kos\": {", "\"Platform Tidak Ada\": {");

        await FluentActions.Awaiting(() => ImportAsync(SeedDocument.Parse(json), email)).Should().ThrowAsync<SeedException>()
            .WithMessage("*Platform Tidak Ada*");

        (await _factory.QueryAsync("select 1 from users where email_normalized = @e", ("e", email.ToLowerInvariant()))).Should().BeEmpty();
        await FluentActions.Awaiting(() => ImportAsync(SeedDocument.Parse("""{"version":2}"""), email)).Should().ThrowAsync<SeedException>();
        var badLegacy = File.ReadAllText(SeedPath()).Replace("\"total_cicilan\": " + ExampleData.Expected.GetProperty("legacy")[0].GetProperty("totalCicilan").GetInt64(), "\"total_cicilan\": 1");
        await FluentActions.Awaiting(() => ImportAsync(SeedDocument.Parse(badLegacy), email)).Should().ThrowAsync<SeedException>().WithMessage("*2026-06*");
    }

    [Fact]
    public async Task Backup_RoundTrip_PreservesBalanceAdjustments()
    {
        var source = await _factory.LoggedInClientAsync();
        await source.PutAsync("/api/settings", new
        {
            saldoAwal = 5_000_000, tanggalSaldoAwal = "2026-11-30", bulanMulaiRencana = "2026-11", gajiDefault = 0,
            tanggalBatasGaji = 25, targetTabunganPerBulan = 0, bufferMinimum = 0,
        });
        var gaji = await source.CreatePlatformAsync("Gaji", "pemasukan");
        await source.PostTransactionAsync(gaji, "2026-12-01", 8_000_000);
        _factory.Clock.Set(new DateTimeOffset(2026, 12, 27, 9, 0, 0, TimeSpan.FromHours(7)));
        (await source.PostAsync("/api/balance-adjustments", new { tanggal = "2026-12-24", saldoNyata = 12_750_000, catatan = "Cek ATM" }))
            .StatusCode.Should().Be(HttpStatusCode.Created);
        var backupJson = await (await source.GetAsync("/api/export/backup.json")).Content.ReadAsStringAsync();
        var root = JsonDocument.Parse(backupJson).RootElement;
        var item = root.GetProperty("balance_adjustments")[0];
        item.GetProperty("selisih").GetInt64().Should().Be(-250_000);
        item.GetProperty("saldo_tercatat").GetInt64().Should().Be(13_000_000);
        item.GetProperty("bulan_anggaran").GetString().Should().Be("2026-12");

        var sourceEmail = root.GetProperty("user").GetProperty("email").GetString()!;
        var email = NewEmail();
        await ImportAsync(SeedDocument.Parse(backupJson.Replace(sourceEmail, email)), email);
        var restored = _factory.CreateClient();
        (await restored.LoginAsync(email, Password)).StatusCode.Should().Be(HttpStatusCode.OK);

        var original = (await (await source.GetAsync("/api/balance-adjustments")).ReadJsonAsync())[0];
        var copy = (await (await restored.GetAsync("/api/balance-adjustments")).ReadJsonAsync())[0];
        foreach (var field in new[] { "tanggal", "saldoNyata", "saldoTercatat", "selisih", "bulanAnggaran", "catatan" })
        {
            copy.GetProperty(field).ToString().Should().Be(original.GetProperty(field).ToString(), field);
        }

        (await (await restored.GetAsync("/api/dashboard")).ReadJsonAsync()).GetProperty("saldoSekarang").GetInt64()
            .Should().Be((await (await source.GetAsync("/api/dashboard")).ReadJsonAsync()).GetProperty("saldoSekarang").GetInt64());
    }

    [Fact]
    public async Task SeedImport_WithoutBalanceAdjustmentsKey_Succeeds()
    {
        var email = NewEmail();
        var json = $$"""
            { "version": 1, "user": { "email": "{{email}}", "name": "Pemilik Contoh" }, "legacy": {} }
            """;
        await ImportAsync(SeedDocument.Parse(json), email);
        (await ScalarAsync("select count(*) from balance_adjustments where user_id = @u", await UserIdAsync(email))).Should().Be(0);

        var example = NewEmail();
        await ImportAsync(SeedDoc(), example);
        (await ScalarAsync("select count(*) from balance_adjustments where user_id = @u", await UserIdAsync(example))).Should().Be(0);
    }

    [Fact]
    public async Task SeedImport_ExtremeSaldo_FailsWithSeedExceptionNotOverflow()
    {
        var email = NewEmail();
        var json = $$"""
            { "version": 1, "user": { "email": "{{email}}", "name": "Pemilik Contoh" },
              "balance_adjustments": [ { "tanggal": "2026-12-24", "saldo_nyata": -9223372036854775808, "saldo_tercatat": 0, "selisih": 0 } ] }
            """;

        var act = () => ImportAsync(SeedDocument.Parse(json), email);

        await act.Should().ThrowAsync<SeedException>();
    }

    [Fact]
    public async Task SeedImport_CreatedAtWithoutOffset_IsTreatedAsUtc()
    {
        var email = NewEmail();
        var json = $$"""
            { "version": 1, "user": { "email": "{{email}}", "name": "Pemilik Contoh" },
              "balance_adjustments": [ { "tanggal": "2026-12-24", "saldo_nyata": 10, "saldo_tercatat": 4, "selisih": 6, "created_at": "2026-12-24T02:00:00" } ] }
            """;

        await ImportAsync(SeedDocument.Parse(json), email);

        var row = (await _factory.QueryAsync("select created_at from balance_adjustments where user_id = @u", ("u", await UserIdAsync(email)))).Single();
        ((DateTime)row["created_at"]!).Should().Be(new DateTime(2026, 12, 24, 2, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task SeedImport_SelisihMismatch_Fails()
    {
        var email = NewEmail();
        var json = $$"""
            { "version": 1, "user": { "email": "{{email}}", "name": "Pemilik Contoh" },
              "balance_adjustments": [ { "tanggal": "2026-12-24", "saldo_nyata": 100, "saldo_tercatat": 40, "selisih": 50 } ] }
            """;

        var act = () => ImportAsync(SeedDocument.Parse(json), email);

        await act.Should().ThrowAsync<SeedException>();
    }

    [Fact]
    public async Task BackupShape_RestoresTransactionsAdjustmentsScenariosAndLoanIds()
    {
        var email = NewEmail();
        var loanId = Guid.NewGuid();
        var txId = Guid.NewGuid();
        var scenarioId = Guid.NewGuid();
        var json = $$"""
            {
              "version": 1,
              "user": { "email": "{{email}}", "name": "Pemilik Contoh" },
              "settings": { "saldo_awal": 1000, "tanggal_saldo_awal": "2026-11-30", "bulan_mulai_rencana": "2026-12", "target_tabungan_per_bulan": 2000000,
                            "buffer_minimum": 400000, "gaji_default": 9100000, "tanggal_batas_gaji": 20, "mata_uang": "IDR", "timezone": "Asia/Jakarta" },
              "platforms": [
                { "name": "Gaji", "jenis": "pemasukan", "aliases": [], "is_active": true, "sort_order": 1, "warna": "#112233", "catatan": "utama" },
                { "name": "Pinjam", "jenis": "pemasukan_tambahan", "aliases": [], "is_active": true, "sort_order": 2 },
                { "name": "Bayar", "jenis": "cicilan_utang", "aliases": ["Bayar lama"], "is_active": false, "sort_order": 3 }
              ],
              "loans": [
                { "id": "{{loanId}}", "nama": "Ke teman", "tipe": "pribadi", "platform_cair": "Pinjam", "platform_cicilan": "Bayar",
                  "cair": 3000000, "bulan_cair": "2026-12", "total_kembali": 4000000,
                  "jadwal_kembali": [ { "bulan": "2027-01", "nominal": 1500000 }, { "bulan": "2027-02", "nominal": 2500000 } ], "status": "aktif" }
              ],
              "plans": { "Gaji": { "2026-12": 9100000 } },
              "transactions": [
                { "id": "{{txId}}", "tanggal": "2026-12-21", "bulan_anggaran": "2026-12", "platform": "Gaji", "nominal": 1000, "keterangan": "uji" }
              ],
              "bill_adjustments": [ { "platform": "Bayar", "bulan": "2027-01", "catatan": "manual" } ],
              "scenarios": [
                { "id": "{{scenarioId}}", "nama": "Tanpa apa-apa",
                  "input": { "excludeLoanIds": [], "includeLoanIds": [], "excludePlatformIds": [], "overrides": [], "extraIncome": [], "extraExpense": [], "loans": [] } }
              ],
              "legacy": {}
            }
            """;

        await ImportAsync(SeedDocument.Parse(json), email);
        await ImportAsync(SeedDocument.Parse(json), email);

        var userId = await UserIdAsync(email);
        (await _factory.QueryAsync("select seed_key, status, total_kembali from loans where id = @i", ("i", loanId))).Single()
            .Should().Contain(new KeyValuePair<string, object?>("seed_key", loanId.ToString())).And.Contain(new KeyValuePair<string, object?>("status", "aktif"));
        (await ScalarAsync("select count(*) from loans where user_id = @u", userId)).Should().Be(1);
        (await ScalarAsync("select count(*) from plan_items where user_id = @u and loan_id is not null", userId)).Should().Be(3);
        (await ScalarAsync("select tanggal_batas_gaji from settings where user_id = @u", userId)).Should().Be(20);
        (await ScalarAsync("select count(*) from transactions where user_id = @u and id = '" + txId + "'", userId)).Should().Be(1);
        (await ScalarAsync("select count(*) from transactions where user_id = @u", userId)).Should().Be(1);
        (await ScalarAsync("select count(*) from bill_adjustments where user_id = @u", userId)).Should().Be(1);
        (await ScalarAsync("select count(*) from platforms where user_id = @u and not is_active and warna is null", userId)).Should().Be(1);
        var scenario = (await _factory.QueryAsync("select nama, input::text as input, hasil_ringkas::text as hasil from scenarios where id = @i", ("i", scenarioId))).Single();
        scenario["nama"].Should().Be("Tanpa apa-apa");
        JsonDocument.Parse((string)scenario["input"]!).RootElement.GetProperty("excludeLoanIds").GetArrayLength().Should().Be(0);
        JsonDocument.Parse((string)scenario["hasil"]!).RootElement.TryGetProperty("bulanMinus", out _).Should().BeTrue();
    }
}
