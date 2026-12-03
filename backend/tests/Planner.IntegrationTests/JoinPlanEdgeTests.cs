using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Planner.Domain.Entities;

namespace Planner.IntegrationTests;

public sealed class JoinPlanEdgeTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public JoinPlanEdgeTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(JoinPlanSeed.Today);
    }

    private static async Task<string> CodeAsync(TestClient owner, Guid plan) =>
        (await (await owner.PostAsync($"/api/join-plans/{plan}/invite")).ReadJsonAsync()).GetProperty("undangan").GetProperty("kode").GetString()!;

    private static JsonElement Row(JsonElement summary, string bulan) =>
        summary.GetProperty("rows").EnumerateArray().Single(r => r.GetProperty("bulan").GetString() == bulan);

    [Fact]
    public async Task EntriesAcrossMonthBoundary_AreBucketedByWibDate()
    {
        var ani = await _factory.UserAsync("Ani");
        await ani.Client.SeedSaldoAsync(10_000_000);
        var plan = await ani.Client.CreatePlanAsync();
        _factory.Clock.Set(new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.FromHours(7)));
        var setor = await ani.Client.EntryAsync(plan, "setor", 1_000_000);
        _factory.Clock.Set(new DateTimeOffset(2027, 1, 1, 0, 30, 0, TimeSpan.FromHours(7)));
        var tarik = await ani.Client.EntryAsync(plan, "tarik", 400_000);

        (await setor.ReadJsonAsync()).GetProperty("tanggal").GetString().Should().Be("2026-12-31");
        (await tarik.ReadJsonAsync()).GetProperty("tanggal").GetString().Should().Be("2027-01-01");
        var summary = await (await ani.Client.GetAsync("/api/summary")).ReadJsonAsync();
        var dec = Row(summary, "2026-12");
        dec.GetProperty("mutasiJoinPlan").GetInt64().Should().Be(1_000_000);
        dec.GetProperty("joinPlan").GetInt64().Should().Be(1_000_000);
        var jan = Row(summary, "2027-01");
        jan.GetProperty("mutasiJoinPlan").GetInt64().Should().Be(-400_000);
        jan.GetProperty("joinPlan").GetInt64().Should().Be(600_000);
        (await ani.Client.DashboardTabunganAsync()).GetProperty("saldoJoinPlan").GetInt64().Should().Be(600_000);
    }

    [Fact]
    public async Task Rejoin_OldMembershipEntriesDoNotCountForNewMembership()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        await budi.Client.SeedSaldoAsync(5_000_000);
        var plan = await ani.Client.CreatePlanAsync();
        await _factory.InviteEmailAsync(plan, budi.Email);
        var code = await CodeAsync(ani.Client, plan);
        (await budi.Client.PostAsync($"/api/gabung/{code}", new { })).StatusCode.Should().Be(HttpStatusCode.Created);
        var oldEntry = (await (await budi.Client.EntryAsync(plan, "setor", 2_000_000)).ReadJsonAsync()).GetProperty("id").GetGuid();
        var budiMember = (await ani.Client.DetailAsync(plan)).Member("Budi").GetProperty("id").GetGuid();
        (await ani.Client.DeleteAsync($"/api/join-plans/{plan}/members/{budiMember}")).StatusCode.Should().Be(HttpStatusCode.OK);
        await _factory.InviteEmailAsync(plan, budi.Email);

        (await budi.Client.PostAsync($"/api/gabung/{code}", new { })).StatusCode.Should().Be(HttpStatusCode.Created);

        (await budi.Client.DeleteAsync($"/api/join-plans/{plan}/entries/{oldEntry}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var over = await budi.Client.EntryAsync(plan, "tarik", 1);
        await over.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "JOIN_PLAN_INSUFFICIENT");
        var detail = await budi.Client.DetailAsync(plan);
        detail.GetProperty("saldoSaya").GetInt64().Should().Be(0);
        detail.GetProperty("anggota").EnumerateArray().Count(m => m.GetProperty("nama").GetString() == "Budi").Should().Be(2);
        (await budi.Client.DashboardTabunganAsync()).GetProperty("saldoJoinPlan").GetInt64().Should().Be(0);
        var list = await (await budi.Client.GetAsync("/api/join-plans")).ReadJsonAsync();
        list.GetProperty("aktif").GetArrayLength().Should().Be(1);
        list.GetProperty("riwayat")[0].GetProperty("status").GetString().Should().Be("dikeluarkan");
    }

    [Fact]
    public async Task Leave_WithZeroBalance_ReturnsZeroAndAddsNoEntry()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        await _factory.AddMemberAsync(plan, budi.Id);
        (await budi.Client.EntryAsync(plan, "setor", 700_000)).StatusCode.Should().Be(HttpStatusCode.Created);
        (await budi.Client.EntryAsync(plan, "tarik", 700_000)).StatusCode.Should().Be(HttpStatusCode.Created);
        var before = (await ani.Client.DetailAsync(plan)).GetProperty("riwayat").GetArrayLength();

        var leave = await budi.Client.PostAsync($"/api/join-plans/{plan}/keluar");

        leave.StatusCode.Should().Be(HttpStatusCode.OK);
        (await leave.ReadJsonAsync()).GetProperty("dikembalikan").GetInt64().Should().Be(0);
        var after = await ani.Client.DetailAsync(plan);
        after.GetProperty("riwayat").GetArrayLength().Should().Be(before);
        after.Member("Budi").GetProperty("status").GetString().Should().Be("keluar");
        (await budi.Client.GetAsync($"/api/join-plans/{plan}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Leave_MemberWithoutEntries_IsAbsentFromBothViews()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        await _factory.AddMemberAsync(plan, budi.Id);

        (await budi.Client.PostAsync($"/api/join-plans/{plan}/keluar")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await ani.Client.DetailAsync(plan)).GetProperty("anggota").EnumerateArray().Select(m => m.GetProperty("nama").GetString())
            .Should().Equal("Ani");
        (await (await budi.Client.GetAsync("/api/join-plans")).ReadJsonAsync()).GetProperty("riwayat").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task DeletePlan_WithoutEntries_LeavesNoTraceInList()
    {
        var ani = await _factory.UserAsync("Ani");
        var plan = await ani.Client.CreatePlanAsync();

        (await ani.Client.DeleteAsync($"/api/join-plans/{plan}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var list = await (await ani.Client.GetAsync("/api/join-plans")).ReadJsonAsync();
        list.GetProperty("aktif").GetArrayLength().Should().Be(0);
        list.GetProperty("riwayat").GetArrayLength().Should().Be(0);
        (await ani.Client.DeleteAsync($"/api/join-plans/{plan}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DisplayName_WhitespaceIsTrimmedOrRejected()
    {
        var blank = await _factory.UserAsync("   ");
        var padded = await _factory.UserAsync("  Citra  ");

        var onlySpaces = await blank.Client.PostAsync("/api/join-plans", new { nama = "A", target = 1, namaTampilan = "   " });
        onlySpaces.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await onlySpaces.ReadJsonAsync()).GetProperty("errors").GetProperty("namaTampilan")[0].GetString().Should().Be("Nama tampilan wajib diisi.");
        (await blank.Client.PostAsync("/api/join-plans", new { nama = "A", target = 1, namaTampilan = "  Dewi  " })).StatusCode.Should().Be(HttpStatusCode.Created);
        var me = await (await blank.Client.GetAsync("/api/auth/me")).ReadJsonAsync();
        me.GetProperty("user").GetProperty("name").GetString().Should().Be("Dewi");

        var plan = await padded.Client.CreatePlanAsync();
        await _factory.InviteEmailAsync(plan, blank.Email);
        (await padded.Client.DetailAsync(plan)).GetProperty("anggota")[0].GetProperty("nama").GetString().Should().Be("Citra");
        var code = await CodeAsync(padded.Client, plan);
        var preview = await (await blank.Client.GetAsync($"/api/gabung/%20{code.ToLowerInvariant()}%20")).ReadJsonAsync();
        preview.GetProperty("pengundang").GetString().Should().Be("Citra");
    }

    [Fact]
    public async Task Join_CapCountsOnlyActiveMembers()
    {
        var ani = await _factory.UserAsync("Ani");
        var plan = await ani.Client.CreatePlanAsync();
        var code = await CodeAsync(ani.Client, plan);
        for (var i = 0; i < 18; i++)
        {
            var (id, _) = await _factory.CreateUserAsync(name: $"Aktif {i}");
            await _factory.AddMemberAsync(plan, id);
        }

        for (var i = 0; i < 3; i++)
        {
            var (id, _) = await _factory.CreateUserAsync(name: $"Keluar {i}");
            var member = await _factory.AddMemberAsync(plan, id);
            await _factory.WithDbAsync(id, async db =>
            {
                var row = await db.JoinPlanMembers.FirstAsync(m => m.Id == member);
                row.Status = JoinPlanMemberStatus.Keluar;
                row.LeftAt = _factory.Clock.Now;
                await db.SaveChangesAsync();
                return 0;
            });
        }

        var last = await _factory.UserAsync("Terakhir");
        var extra = await _factory.UserAsync("Kelebihan");
        await _factory.InviteAsync(plan, last, extra);
        (await last.Client.PostAsync($"/api/gabung/{code}", new { })).StatusCode.Should().Be(HttpStatusCode.Created);
        await (await extra.Client.PostAsync($"/api/gabung/{code}", new { })).AssertProblemAsync(HttpStatusCode.Conflict, "JOIN_PLAN_FULL");
        (await ani.Client.DetailAsync(plan)).GetProperty("jumlahAnggota").GetInt32().Should().Be(20);
    }

    [Fact]
    public async Task Update_ClearsOptionalFields_AndAllowsTargetBelowTotal()
    {
        var ani = await _factory.UserAsync("Ani");
        var created = await ani.Client.PostAsync("/api/join-plans", new { nama = "Motor", target = 5_000_000, targetTanggal = "2026-12-20", emoji = "\U0001F3CD️", warna = "#22C55E" });
        var plan = (await created.ReadJsonAsync()).GetProperty("id").GetGuid();
        (await ani.Client.EntryAsync(plan, "setor", 3_000_000)).StatusCode.Should().Be(HttpStatusCode.Created);

        var put = await ani.Client.PutAsync($"/api/join-plans/{plan}", new { nama = " Motor ", target = 2_000_000, targetTanggal = (string?)null, emoji = (string?)null, warna = (string?)null });

        put.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await put.ReadJsonAsync();
        body.GetProperty("nama").GetString().Should().Be("Motor");
        body.GetProperty("targetTanggal").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("emoji").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("warna").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("tercapai").GetBoolean().Should().BeTrue();
        body.GetProperty("persen").GetInt32().Should().Be(150);
    }

    [Fact]
    public async Task Entry_BoundariesAndKeyReuse()
    {
        var ani = await _factory.UserAsync("Ani");
        var plan = await ani.Client.CreatePlanAsync();
        var other = await ani.Client.CreatePlanAsync("Lain");

        (await ani.Client.EntryAsync(plan, "setor", 1_000_000_000_001)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ani.Client.EntryAsync(plan, "setor", 0)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var max = await ani.Client.EntryAsync(plan, "setor", 1_000_000_000_000, "   ");
        max.StatusCode.Should().Be(HttpStatusCode.Created);
        (await max.ReadJsonAsync()).GetProperty("keterangan").ValueKind.Should().Be(JsonValueKind.Null);

        var key = Guid.NewGuid();
        (await ani.Client.EntryAsync(plan, "setor", 10, key: key)).StatusCode.Should().Be(HttpStatusCode.Created);
        var crossPlan = await ani.Client.EntryAsync(other, "setor", 10, key: key);
        crossPlan.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ani.Client.DetailAsync(other)).GetProperty("riwayat").GetArrayLength().Should().Be(0);
    }
}
