using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Planner.Infrastructure.Seeding;

namespace Planner.IntegrationTests;

public sealed class SeedSecurityTests : IClassFixture<ApiFixture>
{
    private const string Password = "seed-password-123";
    private readonly ApiFactory _factory;

    public SeedSecurityTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@planner.test";

    private async Task ImportAsync(string json, string email, bool reset = false)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<SeedImporter>()
            .ImportAsync(SeedDocument.Parse(json), email, Password, null, reset, CancellationToken.None);
    }

    private async Task<Guid> UserIdAsync(string email) =>
        (Guid)(await _factory.QueryAsync("select id from users where email_normalized = @e", ("e", email.ToLowerInvariant()))).Single()["id"]!;

    private static string Backup(
        Guid loanId, Guid txId, Guid scenarioId, string loanName = "Ke teman", string bulanCair = "2026-12",
        string bulanAnggaran = "2026-12", string planMonth = "2026-12", string adjustmentMonth = "2027-01", string repayMonth = "2027-01",
        string extraUser = "") => $$"""
        {
          "version": 1,
          "user": { "email": "ignored@planner.test", "name": "Pemilik Contoh"{{extraUser}} },
          "settings": { "saldo_awal": 1000, "tanggal_saldo_awal": "2026-11-30", "bulan_mulai_rencana": "2026-12", "target_tabungan_per_bulan": 2000000,
                        "buffer_minimum": 400000, "gaji_default": 9100000, "tanggal_batas_gaji": 20 },
          "platforms": [
            { "name": "Gaji", "jenis": "pemasukan", "aliases": [], "is_active": true, "sort_order": 1 },
            { "name": "Pinjam", "jenis": "pemasukan_tambahan", "aliases": [], "is_active": true, "sort_order": 2 },
            { "name": "Bayar", "jenis": "cicilan_utang", "aliases": [], "is_active": true, "sort_order": 3 }
          ],
          "loans": [
            { "id": "{{loanId}}", "nama": "{{loanName}}", "tipe": "pribadi", "platform_cair": "Pinjam", "platform_cicilan": "Bayar",
              "cair": 3000000, "bulan_cair": "{{bulanCair}}", "total_kembali": 4000000,
              "jadwal_kembali": [ { "bulan": "{{repayMonth}}", "nominal": 1500000 }, { "bulan": "2027-02", "nominal": 2500000 } ], "status": "aktif" }
          ],
          "plans": { "Gaji": { "{{planMonth}}": 9100000 } },
          "transactions": [
            { "id": "{{txId}}", "tanggal": "2026-12-21", "bulan_anggaran": "{{bulanAnggaran}}", "platform": "Gaji", "nominal": 1000, "keterangan": "uji" }
          ],
          "bill_adjustments": [ { "platform": "Bayar", "bulan": "{{adjustmentMonth}}", "catatan": "manual" } ],
          "scenarios": [
            { "id": "{{scenarioId}}", "nama": "Tanpa pinjaman",
              "input": { "excludeLoanIds": ["{{loanId}}"], "includeLoanIds": [], "excludePlatformIds": [], "overrides": [], "extraIncome": [], "extraExpense": [], "loans": [] } }
          ],
          "legacy": {}
        }
        """;

    [Fact]
    public async Task ResetPassword_RevokesExistingSessions_PlainReimportKeepsThem()
    {
        var email = NewEmail();
        var json = Backup(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await ImportAsync(json, email);
        var client = _factory.CreateClient();
        (await client.LoginAsync(email, Password)).StatusCode.Should().Be(HttpStatusCode.OK);

        await ImportAsync(json, email);
        (await client.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);

        await ImportAsync(json, email, reset: true);
        (await client.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _factory.CreateClient().LoginAsync(email, Password)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("bulanCair", "bulan_cair")]
    [InlineData("bulanAnggaran", "bulan_anggaran")]
    [InlineData("planMonth", "plans")]
    [InlineData("adjustmentMonth", "bill_adjustments")]
    [InlineData("repayMonth", "jadwal_kembali")]
    public async Task MonthOutsideBounds_IsRejected_AndNothingIsPersisted(string field, string expectedInMessage)
    {
        var email = NewEmail();
        var (loan, tx, scenario) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var json = field switch
        {
            "bulanCair" => Backup(loan, tx, scenario, bulanCair: "2099-01"),
            "bulanAnggaran" => Backup(loan, tx, scenario, bulanAnggaran: "2099-01"),
            "planMonth" => Backup(loan, tx, scenario, planMonth: "2099-01"),
            "adjustmentMonth" => Backup(loan, tx, scenario, adjustmentMonth: "2099-01"),
            _ => Backup(loan, tx, scenario, repayMonth: "2099-01"),
        };

        await FluentActions.Awaiting(() => ImportAsync(json, email)).Should().ThrowAsync<SeedException>().WithMessage($"*{expectedInMessage}*");

        (await _factory.QueryAsync("select 1 from users where email_normalized = @e", ("e", email.ToLowerInvariant()))).Should().BeEmpty();
        (await _factory.QueryAsync("select 1 from loans where id = @i", ("i", loan))).Should().BeEmpty();
    }

    [Fact]
    public async Task ShortPasswordInEnv_ExitCode2_NothingPersisted()
    {
        var email = NewEmail();
        var file = Path.GetTempFileName();
        await File.WriteAllTextAsync(file, Backup(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));
        string? Env(string key) => key == SeedCli.EmailVariable ? email : key == SeedCli.PasswordVariable ? "short-9ch" : null;

        var exit = await SeedCli.RunAsync(["--file", file], _factory.Services, Env);

        File.Delete(file);
        exit.Should().Be(2);
        (await _factory.QueryAsync("select 1 from users where email_normalized = @e", ("e", email.ToLowerInvariant()))).Should().BeEmpty();
    }

    [Fact]
    public async Task UserPasswordInDocument_IsNeverUsed()
    {
        var email = NewEmail();
        var json = Backup(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), extraUser: ", \"password\": \"from-the-file-123\"");

        await ImportAsync(json, email);

        (await _factory.CreateClient().LoginAsync(email, "from-the-file-123")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _factory.CreateClient().LoginAsync(email, Password)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task BackupRestore_IdsOwnedByAnotherUser_GetNewIds_AndScenarioReferencesFollow()
    {
        var (loan, tx, scenario) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var json = Backup(loan, tx, scenario);
        var owner = NewEmail();
        var other = NewEmail();
        await ImportAsync(json, owner);

        await ImportAsync(json, other);
        await ImportAsync(json, other);

        var ownerId = await UserIdAsync(owner);
        var otherId = await UserIdAsync(other);
        (await _factory.QueryAsync("select 1 from loans where id = @i and user_id = @u", ("i", loan), ("u", ownerId))).Should().HaveCount(1);
        (await _factory.QueryAsync("select 1 from transactions where id = @i and user_id = @u", ("i", tx), ("u", ownerId))).Should().HaveCount(1);
        (await _factory.QueryAsync("select 1 from scenarios where id = @i and user_id = @u", ("i", scenario), ("u", ownerId))).Should().HaveCount(1);

        var loans = await _factory.QueryAsync("select id from loans where user_id = @u", ("u", otherId));
        var otherLoanId = (Guid)loans.Single()["id"]!;
        otherLoanId.Should().NotBe(loan);
        (await _factory.QueryAsync("select 1 from transactions where user_id = @u", ("u", otherId))).Should().HaveCount(1);
        var scenarios = await _factory.QueryAsync("select id, input::text as input from scenarios where user_id = @u", ("u", otherId));
        scenarios.Should().ContainSingle();
        ((Guid)scenarios[0]["id"]!).Should().NotBe(scenario);
        JsonDocument.Parse((string)scenarios[0]["input"]!).RootElement.GetProperty("excludeLoanIds")[0].GetString().Should().Be(otherLoanId.ToString());
        var ownerScenario = (await _factory.QueryAsync("select input::text as input from scenarios where id = @i", ("i", scenario))).Single();
        JsonDocument.Parse((string)ownerScenario["input"]!).RootElement.GetProperty("excludeLoanIds")[0].GetString().Should().Be(loan.ToString());
    }

    [Fact]
    public async Task BackupRestore_SameUser_UpsertsById()
    {
        var (loan, tx, scenario) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var email = NewEmail();
        await ImportAsync(Backup(loan, tx, scenario), email);

        await ImportAsync(Backup(loan, tx, scenario, loanName: "Nama baru"), email);

        (await _factory.QueryAsync("select nama from loans where id = @i", ("i", loan))).Single()["nama"].Should().Be("Nama baru");
        var userId = await UserIdAsync(email);
        (await _factory.QueryAsync("select 1 from loans where user_id = @u", ("u", userId))).Should().HaveCount(1);
        (await _factory.QueryAsync("select 1 from transactions where user_id = @u", ("u", userId))).Should().HaveCount(1);
        (await _factory.QueryAsync("select 1 from scenarios where user_id = @u", ("u", userId))).Should().HaveCount(1);
    }
}
