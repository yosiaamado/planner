using System.Net;
using System.Text.Json;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.IntegrationTests;

public sealed class JoinPlanTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public JoinPlanTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(JoinPlanSeed.Today);
    }

    [Fact]
    public async Task Create_InvalidFields_Returns400()
    {
        var ani = await _factory.UserAsync("Ani");

        var response = await ani.Client.PostAsync("/api/join-plans", new { nama = "", target = 0, targetTanggal = "2026-12-02", warna = "red" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        errors.GetProperty("nama")[0].GetString().Should().Be("Nama wajib diisi.");
        errors.GetProperty("target")[0].GetString().Should().Be("Target harus antara 1 dan 1.000.000.000.000.");
        errors.GetProperty("targetTanggal")[0].GetString().Should().Be("Tanggal target tidak boleh sebelum hari ini.");
        errors.GetProperty("warna")[0].GetString().Should().Be("Warna harus berformat #RRGGBB.");

        var tooLong = await ani.Client.PostAsync("/api/join-plans", new { nama = new string('a', 61), target = 1 });
        (await tooLong.ReadJsonAsync()).GetProperty("errors").GetProperty("nama")[0].GetString().Should().Be("Nama maksimal 60 karakter.");
        var badEmoji = await ani.Client.PostAsync("/api/join-plans", new { nama = "Ok", target = 1, emoji = "abc" });
        (await badEmoji.ReadJsonAsync()).GetProperty("errors").GetProperty("emoji")[0].GetString().Should().Be("Emoji tidak valid.");
    }

    [Fact]
    public async Task Create_EmptyUserName_RequiresNamaTampilan()
    {
        var blank = await _factory.UserAsync("");

        var missing = await blank.Client.PostAsync("/api/join-plans", new { nama = "Liburan", target = 1_000_000 });

        missing.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await missing.ReadJsonAsync()).GetProperty("errors").TryGetProperty("namaTampilan", out _).Should().BeTrue();
        var created = await blank.Client.PostAsync("/api/join-plans", new { nama = "Liburan", target = 1_000_000, namaTampilan = "Ani" });
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        created.Headers.Location!.ToString().Should().StartWith("/api/join-plans/");
        var me = await (await blank.Client.GetAsync("/api/auth/me")).ReadJsonAsync();
        me.GetProperty("user").GetProperty("name").GetString().Should().Be("Ani");
    }

    [Fact]
    public async Task Deposit_AC2_DashboardFigures()
    {
        var ani = await _factory.UserAsync("Ani");
        await ani.Client.SeedSaldoAsync(10_000_000);
        var plan = await ani.Client.CreatePlanAsync();

        (await ani.Client.EntryAsync(plan, "setor", 1_500_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        var tabungan = await ani.Client.DashboardTabunganAsync();
        tabungan.GetProperty("saldoUtama").GetInt64().Should().Be(8_500_000);
        tabungan.GetProperty("saldoJoinPlan").GetInt64().Should().Be(1_500_000);
        tabungan.GetProperty("totalAset").GetInt64().Should().Be(10_000_000);
        var summary = await (await ani.Client.GetAsync("/api/summary")).ReadJsonAsync();
        var row = summary.GetProperty("rows").EnumerateArray().Single(r => r.GetProperty("bulan").GetString() == "2026-12");
        row.GetProperty("joinPlan").GetInt64().Should().Be(1_500_000);
        row.GetProperty("mutasiJoinPlan").GetInt64().Should().Be(1_500_000);
        row.GetProperty("totalAset").GetInt64().Should().Be(row.GetProperty("saldo").GetInt64() + 1_500_000);
        var grid = await (await ani.Client.GetAsync("/api/plans/grid?from=2026-12&to=2026-12")).ReadJsonAsync();
        grid.GetProperty("summary")[0].GetProperty("joinPlan").GetInt64().Should().Be(1_500_000);
    }

    [Fact]
    public async Task Progress_AC3()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        await _factory.AddMemberAsync(plan, budi.Id);
        await ani.Client.EntryAsync(plan, "setor", 1_500_000);
        await budi.Client.EntryAsync(plan, "setor", 2_000_000);

        var detail = await budi.Client.DetailAsync(plan);

        detail.GetProperty("total").GetInt64().Should().Be(3_500_000);
        detail.GetProperty("persen").GetInt32().Should().Be(70);
        detail.GetProperty("tercapai").GetBoolean().Should().BeFalse();
        detail.GetProperty("saldoSaya").GetInt64().Should().Be(2_000_000);
        await budi.Client.EntryAsync(plan, "setor", 2_000_000);
        var after = await budi.Client.DetailAsync(plan);
        after.GetProperty("persen").GetInt32().Should().Be(110);
        after.GetProperty("tercapai").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Withdraw_OverBalance_Returns422()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        await _factory.AddMemberAsync(plan, budi.Id);
        await ani.Client.EntryAsync(plan, "setor", 1_500_000);
        await budi.Client.EntryAsync(plan, "setor", 2_000_000);

        var response = await ani.Client.EntryAsync(plan, "tarik", 1_600_000);

        await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "JOIN_PLAN_INSUFFICIENT");
        var body = await response.ReadJsonAsync();
        body.GetProperty("saldoTersedia").GetInt64().Should().Be(1_500_000);
        body.GetProperty("detail").GetString().Should().Be("Saldo kamu di Join Plan ini tidak cukup. Maksimal penarikan Rp1.500.000.");
        (await ani.Client.EntryAsync(plan, "tarik", 1_500_000)).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task EntryValidation_Returns400()
    {
        var ani = await _factory.UserAsync("Ani");
        var plan = await ani.Client.CreatePlanAsync();

        var response = await ani.Client.PostAsync($"/api/join-plans/{plan}/entries", new { nominal = 0, keterangan = new string('x', 201) });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        foreach (var field in new[] { "tipe", "nominal", "keterangan", "idempotencyKey" })
        {
            errors.TryGetProperty(field, out _).Should().BeTrue(field);
        }
    }

    [Fact]
    public async Task DoubleSubmit_SameKey_OneEntry()
    {
        var ani = await _factory.UserAsync("Ani");
        await ani.Client.SeedSaldoAsync(10_000_000);
        var plan = await ani.Client.CreatePlanAsync();
        var key = Guid.NewGuid();

        var first = await ani.Client.EntryAsync(plan, "setor", 1_000_000, key: key);
        var second = await ani.Client.EntryAsync(plan, "setor", 9_000_000, key: key);

        first.StatusCode.Should().Be(HttpStatusCode.Created);
        second.StatusCode.Should().Be(HttpStatusCode.OK);
        (await second.ReadJsonAsync()).GetProperty("id").GetGuid().Should().Be((await first.ReadJsonAsync()).GetProperty("id").GetGuid());
        (await ani.Client.DetailAsync(plan)).GetProperty("riwayat").GetArrayLength().Should().Be(1);
        (await ani.Client.DashboardTabunganAsync()).GetProperty("saldoJoinPlan").GetInt64().Should().Be(1_000_000);
    }

    [Fact]
    public async Task RemoveMember_AC11()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        await budi.Client.SeedSaldoAsync(10_000_000);
        var plan = await ani.Client.CreatePlanAsync();
        var budiMember = await _factory.AddMemberAsync(plan, budi.Id);
        await ani.Client.EntryAsync(plan, "setor", 1_500_000);
        await budi.Client.EntryAsync(plan, "setor", 2_000_000);

        var response = await ani.Client.DeleteAsync($"/api/join-plans/{plan}/members/{budiMember}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.ReadJsonAsync()).GetProperty("dikembalikan").GetInt64().Should().Be(2_000_000);
        var tabungan = await budi.Client.DashboardTabunganAsync();
        tabungan.GetProperty("saldoUtama").GetInt64().Should().Be(10_000_000);
        tabungan.GetProperty("saldoJoinPlan").GetInt64().Should().Be(0);
        var detail = await ani.Client.DetailAsync(plan);
        detail.GetProperty("total").GetInt64().Should().Be(1_500_000);
        detail.GetProperty("persen").GetInt32().Should().Be(30);
        var row = detail.Member("Budi");
        row.GetProperty("status").GetString().Should().Be("dikeluarkan");
        row.GetProperty("saldo").GetInt64().Should().Be(0);
        row.GetProperty("totalSetor").GetInt64().Should().Be(2_000_000);
        detail.GetProperty("riwayat").EnumerateArray()
            .Should().Contain(e => e.GetProperty("sistem").GetBoolean() && e.GetProperty("tipe").GetString() == "tarik");
        (await budi.Client.GetAsync($"/api/join-plans/{plan}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var list = await (await budi.Client.GetAsync("/api/join-plans")).ReadJsonAsync();
        list.GetProperty("aktif").GetArrayLength().Should().Be(0);
        var riwayat = list.GetProperty("riwayat")[0];
        riwayat.GetProperty("status").GetString().Should().Be("dikeluarkan");
        riwayat.GetProperty("totalSetor").GetInt64().Should().Be(2_000_000);
        riwayat.GetProperty("totalTarik").GetInt64().Should().Be(2_000_000);
        riwayat.GetProperty("berakhir").GetString().Should().Be("2026-12-03");
    }

    [Fact]
    public async Task RemoveMember_UnknownOrEndedMember_Returns404()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        var budiMember = await _factory.AddMemberAsync(plan, budi.Id);
        (await ani.Client.DeleteAsync($"/api/join-plans/{plan}/members/{budiMember}")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await ani.Client.DeleteAsync($"/api/join-plans/{plan}/members/{budiMember}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ani.Client.DeleteAsync($"/api/join-plans/{plan}/members/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Leave_ReturnsBalance()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        await _factory.AddMemberAsync(plan, budi.Id);
        await budi.Client.EntryAsync(plan, "setor", 2_000_000);

        var response = await budi.Client.PostAsync($"/api/join-plans/{plan}/keluar");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.ReadJsonAsync()).GetProperty("dikembalikan").GetInt64().Should().Be(2_000_000);
        (await ani.Client.DetailAsync(plan)).Member("Budi").GetProperty("status").GetString().Should().Be("keluar");
        (await budi.Client.PostAsync($"/api/join-plans/{plan}/keluar")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Owner_CannotLeave()
    {
        var ani = await _factory.UserAsync("Ani");
        var plan = await ani.Client.CreatePlanAsync();
        var ownerMember = (await ani.Client.DetailAsync(plan)).GetProperty("memberIdSaya").GetGuid();

        await (await ani.Client.PostAsync($"/api/join-plans/{plan}/keluar")).AssertProblemAsync(HttpStatusCode.Conflict, "JOIN_PLAN_OWNER_CANNOT_LEAVE");
        await (await ani.Client.DeleteAsync($"/api/join-plans/{plan}/members/{ownerMember}")).AssertProblemAsync(HttpStatusCode.Conflict, "JOIN_PLAN_OWNER_CANNOT_LEAVE");
    }

    [Fact]
    public async Task DeletePlan_ReturnsAllBalances()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        await budi.Client.SeedSaldoAsync(10_000_000);
        var plan = await ani.Client.CreatePlanAsync();
        await _factory.AddMemberAsync(plan, budi.Id);
        await ani.Client.EntryAsync(plan, "setor", 1_500_000);
        await budi.Client.EntryAsync(plan, "setor", 2_000_000);

        var response = await ani.Client.DeleteAsync($"/api/join-plans/{plan}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        foreach (var user in new[] { ani, budi })
        {
            (await user.Client.GetAsync($"/api/join-plans/{plan}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
            var list = await (await user.Client.GetAsync("/api/join-plans")).ReadJsonAsync();
            list.GetProperty("aktif").GetArrayLength().Should().Be(0);
            list.GetProperty("riwayat")[0].GetProperty("status").GetString().Should().Be("rencana_dihapus");
            (await user.Client.DashboardTabunganAsync()).GetProperty("saldoJoinPlan").GetInt64().Should().Be(0);
        }

        (await budi.Client.DashboardTabunganAsync()).GetProperty("saldoUtama").GetInt64().Should().Be(10_000_000);
    }

    [Fact]
    public async Task DeleteEntry_Rules()
    {
        var ani = await _factory.UserAsync("Ani");
        var plan = await ani.Client.CreatePlanAsync();
        var setor = (await (await ani.Client.EntryAsync(plan, "setor", 1_000_000)).ReadJsonAsync()).GetProperty("id").GetGuid();
        var tarik = (await (await ani.Client.EntryAsync(plan, "tarik", 1_000_000)).ReadJsonAsync()).GetProperty("id").GetGuid();
        var memberId = (await ani.Client.DetailAsync(plan)).GetProperty("memberIdSaya").GetGuid();
        var system = await _factory.WithDbAsync(ani.Id, async db =>
        {
            var entry = new JoinPlanEntry
            {
                UserId = ani.Id, JoinPlanId = plan, MemberId = memberId, Tanggal = new DateOnly(2026, 12, 3),
                BulanAnggaran = new YearMonth(2026, 12), Tipe = SavingsTipe.Setor, Nominal = 10, Sistem = true, CreatedAt = _factory.Clock.Now,
            };
            db.JoinPlanEntries.Add(entry);
            await db.SaveChangesAsync();
            return entry.Id;
        });

        await (await ani.Client.DeleteAsync($"/api/join-plans/{plan}/entries/{setor}")).AssertProblemAsync(HttpStatusCode.Conflict, "JOIN_PLAN_BALANCE_NEGATIVE");
        await (await ani.Client.DeleteAsync($"/api/join-plans/{plan}/entries/{system}")).AssertProblemAsync(HttpStatusCode.Conflict, "JOIN_PLAN_ENTRY_SYSTEM");
        (await ani.Client.DeleteAsync($"/api/join-plans/{plan}/entries/{tarik}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ani.Client.DeleteAsync($"/api/join-plans/{plan}/entries/{setor}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Detail_ExposesNoPrivateFields()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        await _factory.AddMemberAsync(plan, budi.Id);
        await ani.Client.EntryAsync(plan, "setor", 1_500_000, "Gaji Desember");

        var forBudi = await (await budi.Client.GetAsync($"/api/join-plans/{plan}")).Content.ReadAsStringAsync();
        var forAni = await ani.Client.DetailAsync(plan);

        forBudi.Should().NotContain(ani.Email).And.NotContain(ani.Id.ToString()).And.NotContain("\"userId\"").And.NotContain("\"email\"");
        forBudi.Should().NotContain("ownerUserId").And.NotContain("Gaji Desember");
        using var parsed = JsonDocument.Parse(forBudi);
        parsed.RootElement.GetProperty("riwayat")[0].GetProperty("keterangan").ValueKind.Should().Be(JsonValueKind.Null);
        parsed.RootElement.GetProperty("riwayat")[0].GetProperty("milikSaya").GetBoolean().Should().BeFalse();
        forAni.GetProperty("riwayat")[0].GetProperty("keterangan").GetString().Should().Be("Gaji Desember");
    }

    [Fact]
    public async Task Update_OwnerOnly_AndTargetDateRule()
    {
        var ani = await _factory.UserAsync("Ani");
        var plan = await ani.Client.CreatePlanAsync();

        var ok = await ani.Client.PutAsync($"/api/join-plans/{plan}", new { nama = "Baru", target = 100, targetTanggal = "2026-12-03" });
        var past = await ani.Client.PutAsync($"/api/join-plans/{plan}", new { nama = "Baru", target = 100, targetTanggal = "2026-12-01" });

        ok.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ok.ReadJsonAsync()).GetProperty("nama").GetString().Should().Be("Baru");
        past.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await past.ReadJsonAsync()).GetProperty("errors").TryGetProperty("targetTanggal", out _).Should().BeTrue();
        var unchanged = await ani.Client.PutAsync($"/api/join-plans/{plan}", new { nama = "Baru", target = 200, targetTanggal = "2026-12-03" });
        unchanged.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
