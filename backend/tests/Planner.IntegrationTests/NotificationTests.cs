using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Planner.Domain.Entities;

namespace Planner.IntegrationTests;

public sealed class NotificationTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public NotificationTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(JoinPlanSeed.Today);
    }

    private static async Task<List<JsonElement>> ItemsAsync(JoinPlanUser user, string? query = null) =>
        (await (await user.Client.GetAsync("/api/notifications" + query)).ReadJsonAsync()).GetProperty("items").EnumerateArray().ToList();

    private static async Task<List<JsonElement>> OfTipeAsync(JoinPlanUser user, string tipe) =>
        (await ItemsAsync(user)).Where(i => i.GetProperty("tipe").GetString() == tipe).ToList();

    private static async Task<JsonElement> SingleAsync(JoinPlanUser user, string tipe) =>
        (await OfTipeAsync(user, tipe)).Should().ContainSingle().Subject;

    private static async Task<string> LabelAsync(JoinPlanUser owner, Guid plan)
    {
        var detail = await owner.Client.DetailAsync(plan);
        return $"{detail.GetProperty("emoji").GetString()} {detail.GetProperty("nama").GetString()}";
    }

    private static async Task<string> NewCodeAsync(JoinPlanUser owner, Guid plan) =>
        (await (await owner.Client.PostAsync($"/api/join-plans/{plan}/invite")).ReadJsonAsync())
            .GetProperty("undangan").GetProperty("kode").GetString()!;

    private static async Task InviteViaApiAsync(JoinPlanUser owner, Guid plan, string email) =>
        (await owner.Client.PostAsync($"/api/join-plans/{plan}/emails", new { email })).IsSuccessStatusCode.Should().BeTrue();

    private async Task<JoinPlanUser> UserWithSaldoAsync(string name)
    {
        var user = await _factory.UserAsync(name);
        await user.Client.SeedSaldoAsync(10_000_000);
        return user;
    }

    private static async Task JoinAsync(JoinPlanUser owner, JoinPlanUser joiner, Guid plan, string code)
    {
        await InviteViaApiAsync(owner, plan, joiner.Email);
        (await joiner.Client.PostAsync($"/api/gabung/{code}", new { })).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task LateBills_AreListedFromTheDayAfterTheirDueDay_UntilPaid()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var paylater = seed.PlatformIds["Paylater A"];
        async Task<List<JsonElement>> LateAsync(int year, int month, int day)
        {
            _factory.Clock.Set(new DateTimeOffset(year, month, day, 9, 0, 0, TimeSpan.FromHours(7)));
            var list = (await (await seed.Client.GetAsync("/api/notifications")).ReadJsonAsync()).GetProperty("terlambat").EnumerateArray().ToList();
            var count = await (await seed.Client.GetAsync("/api/notifications/unread-count")).ReadJsonAsync();
            count.GetProperty("terlambat").GetInt32().Should().Be(list.Count);
            count.GetProperty("belumDibaca").GetInt32().Should().Be(0);
            return list;
        }

        (await LateAsync(2026, 12, 20)).Should().BeEmpty("no platform has a due day yet");
        (await seed.Client.PutAsync($"/api/platforms/{paylater}", new { name = "Paylater A", jenis = "cicilan_utang", tanggalJatuhTempo = 10 })).StatusCode.Should().Be(HttpStatusCode.OK);

        (await LateAsync(2026, 12, 10)).Should().BeEmpty("the due day itself is not late");
        var late = (await LateAsync(2026, 12, 11)).Should().ContainSingle().Subject;
        late.GetProperty("platformName").GetString().Should().Be("Paylater A");
        late.GetProperty("bulan").GetString().Should().Be("2026-12");
        late.GetProperty("jatuhTempo").GetString().Should().Be("2026-12-10");
        late.GetProperty("sisa").GetInt64().Should().BePositive();

        // After payday January runs, but December's bill is still late and January's is not due yet.
        (await LateAsync(2026, 12, 29)).Should().ContainSingle().Which.GetProperty("bulan").GetString().Should().Be("2026-12");
        (await seed.Client.PostAsync("/api/bills/mark-paid", new { platformId = paylater, bulan = "2026-12" })).IsSuccessStatusCode.Should().BeTrue();
        (await LateAsync(2026, 12, 29)).Should().BeEmpty();
    }

    [Fact]
    public async Task Notifications_FanOut_PerEvent()
    {
        var ani = await UserWithSaldoAsync("Ani");
        var budi = await UserWithSaldoAsync("Budi");
        var cici = await UserWithSaldoAsync("Cici");
        var dewi = await UserWithSaldoAsync("Dewi");
        var plan = await ani.Client.CreatePlanAsync("Liburan Bali", 5_000_000);
        var label = await LabelAsync(ani, plan);
        var code = await NewCodeAsync(ani, plan);

        // jp_undangan: only for an existing account; the owner gets nothing.
        await InviteViaApiAsync(ani, plan, budi.Email);
        await InviteViaApiAsync(ani, plan, "belum.daftar@example.com");
        var undangan = await SingleAsync(budi, "jp_undangan");
        undangan.GetProperty("judul").GetString().Should().Be("Undangan Join Plan");
        undangan.GetProperty("pesan").GetString().Should().Be($"Ani mengundang kamu ke {label}.");
        undangan.GetProperty("link").ValueKind.Should().Be(JsonValueKind.Null);
        undangan.GetProperty("dibaca").GetBoolean().Should().BeFalse();
        (await ItemsAsync(ani)).Should().BeEmpty();

        // jp_gabung: active members except the joiner.
        (await budi.Client.PostAsync($"/api/gabung/{code}", new { })).StatusCode.Should().Be(HttpStatusCode.Created);
        var gabung = await SingleAsync(ani, "jp_gabung");
        gabung.GetProperty("judul").GetString().Should().Be("Anggota baru");
        gabung.GetProperty("pesan").GetString().Should().Be($"Budi bergabung ke {label}.");
        gabung.GetProperty("link").GetString().Should().Be($"/join-plan/{plan}");
        await JoinAsync(ani, cici, plan, code);
        await JoinAsync(ani, dewi, plan, code);
        (await OfTipeAsync(budi, "jp_gabung")).Select(i => i.GetProperty("pesan").GetString()).Should()
            .BeEquivalentTo($"Cici bergabung ke {label}.", $"Dewi bergabung ke {label}.");
        (await OfTipeAsync(dewi, "jp_gabung")).Should().BeEmpty();

        // jp_setor / jp_tarik: everyone except the actor.
        (await budi.Client.EntryAsync(plan, "setor", 500_000)).StatusCode.Should().Be(HttpStatusCode.Created);
        var setor = await SingleAsync(ani, "jp_setor");
        setor.GetProperty("judul").GetString().Should().Be("Setoran baru");
        setor.GetProperty("pesan").GetString().Should().Be($"Budi setor Rp500.000 ke {label}.");
        setor.GetProperty("link").GetString().Should().Be($"/join-plan/{plan}");
        (await budi.Client.EntryAsync(plan, "tarik", 100_000)).StatusCode.Should().Be(HttpStatusCode.Created);
        var tarik = await SingleAsync(cici, "jp_tarik");
        tarik.GetProperty("judul").GetString().Should().Be("Penarikan");
        tarik.GetProperty("pesan").GetString().Should().Be($"Budi tarik Rp100.000 dari {label}.");
        (await OfTipeAsync(budi, "jp_setor")).Should().BeEmpty();
        (await OfTipeAsync(budi, "jp_tarik")).Should().BeEmpty();

        // Deleting an entry notifies nobody.
        var entryId = (await (await dewi.Client.EntryAsync(plan, "setor", 200_000)).ReadJsonAsync()).GetProperty("id").GetGuid();
        var before = (await ItemsAsync(ani)).Count;
        (await dewi.Client.DeleteAsync($"/api/join-plans/{plan}/entries/{entryId}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ItemsAsync(ani)).Should().HaveCount(before);

        // jp_diubah: members except the owner; emoji/colour only changes send nothing.
        (await ani.Client.PutAsync($"/api/join-plans/{plan}", new { nama = "Liburan Bali", target = 6_000_000, emoji = "\U0001F3DD️", warna = "#111111" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await ani.Client.PutAsync($"/api/join-plans/{plan}", new { nama = "Liburan Bali", target = 6_000_000, emoji = "\U0001F3DD️", warna = "#222222" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        var diubah = await SingleAsync(budi, "jp_diubah");
        diubah.GetProperty("judul").GetString().Should().Be("Join Plan diubah");
        diubah.GetProperty("pesan").GetString().Should().Be($"Ani mengubah {await LabelAsync(ani, plan)}: target Rp6.000.000.");
        (await OfTipeAsync(ani, "jp_diubah")).Should().BeEmpty();

        // jp_keluar: remaining active members.
        (await cici.Client.PostAsync($"/api/join-plans/{plan}/keluar")).StatusCode.Should().Be(HttpStatusCode.OK);
        var keluar = await SingleAsync(ani, "jp_keluar");
        keluar.GetProperty("judul").GetString().Should().Be("Anggota keluar");
        keluar.GetProperty("pesan").GetString().Should().Be($"Cici keluar dari {await LabelAsync(ani, plan)}.");
        (await OfTipeAsync(dewi, "jp_keluar")).Should().HaveCount(1);
        (await OfTipeAsync(cici, "jp_keluar")).Should().BeEmpty();

        // jp_dikeluarkan: the removed user and the other members, not the owner.
        var budiMember = (await ani.Client.DetailAsync(plan)).Member("Budi").GetProperty("id").GetGuid();
        (await ani.Client.DeleteAsync($"/api/join-plans/{plan}/members/{budiMember}")).StatusCode.Should().Be(HttpStatusCode.OK);
        var self = await SingleAsync(budi, "jp_dikeluarkan");
        self.GetProperty("judul").GetString().Should().Be("Kamu dikeluarkan");
        self.GetProperty("pesan").GetString().Should().Be($"Kamu dikeluarkan dari {await LabelAsync(ani, plan)}. Saldo Rp400.000 dikembalikan ke saldo utama.");
        self.GetProperty("link").GetString().Should().Be("/join-plan");
        var other = await SingleAsync(dewi, "jp_dikeluarkan");
        other.GetProperty("judul").GetString().Should().Be("Anggota dikeluarkan");
        other.GetProperty("pesan").GetString().Should().Be($"Budi dikeluarkan dari {await LabelAsync(ani, plan)}.");
        other.GetProperty("link").GetString().Should().Be($"/join-plan/{plan}");
        (await OfTipeAsync(ani, "jp_dikeluarkan")).Should().BeEmpty();

        // jp_dihapus: members except the owner, with their own returned saldo.
        await dewi.Client.EntryAsync(plan, "setor", 300_000);
        (await ani.Client.DeleteAsync($"/api/join-plans/{plan}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var dihapus = await SingleAsync(dewi, "jp_dihapus");
        dihapus.GetProperty("judul").GetString().Should().Be("Join Plan dihapus");
        dihapus.GetProperty("pesan").GetString().Should().Be($"Ani menghapus {label}. Saldo Rp300.000 dikembalikan ke saldo utama.");
        dihapus.GetProperty("link").GetString().Should().Be("/join-plan");
        (await OfTipeAsync(ani, "jp_dihapus")).Should().BeEmpty();
        (await OfTipeAsync(budi, "jp_dihapus")).Should().BeEmpty();
        (await OfTipeAsync(cici, "jp_dihapus")).Should().BeEmpty();
    }

    [Fact]
    public async Task Dihapus_ZeroSaldo_OmitsAmount()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        var label = await LabelAsync(ani, plan);
        await _factory.AddMemberAsync(plan, budi.Id);

        (await ani.Client.DeleteAsync($"/api/join-plans/{plan}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await SingleAsync(budi, "jp_dihapus")).GetProperty("pesan").GetString().Should().Be($"Ani menghapus {label}.");
    }

    [Fact]
    public async Task Tercapai_OnlyOnCrossing()
    {
        var ani = await UserWithSaldoAsync("Ani");
        var budi = await UserWithSaldoAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync("Target Kecil", 1_000_000);
        var label = await LabelAsync(ani, plan);
        await _factory.AddMemberAsync(plan, budi.Id);

        await budi.Client.EntryAsync(plan, "setor", 600_000);
        (await OfTipeAsync(ani, "jp_tercapai")).Should().BeEmpty();

        await ani.Client.EntryAsync(plan, "setor", 400_000);
        foreach (var user in new[] { ani, budi })
        {
            var tercapai = await SingleAsync(user, "jp_tercapai");
            tercapai.GetProperty("judul").GetString().Should().Be("Target tercapai \U0001F389");
            tercapai.GetProperty("pesan").GetString().Should().Be($"{label} mencapai target Rp1.000.000.");
            tercapai.GetProperty("link").GetString().Should().Be($"/join-plan/{plan}");
        }

        await ani.Client.EntryAsync(plan, "setor", 100_000);
        await budi.Client.EntryAsync(plan, "setor", 100_000);
        (await OfTipeAsync(ani, "jp_tercapai")).Should().HaveCount(1);
        (await OfTipeAsync(budi, "jp_tercapai")).Should().HaveCount(1);

        // Target edits: raising it above the total, then lowering it back, is a new crossing.
        (await ani.Client.PutAsync($"/api/join-plans/{plan}", new { nama = "Target Kecil", target = 5_000_000 })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await OfTipeAsync(budi, "jp_tercapai")).Should().HaveCount(1);
        (await ani.Client.PutAsync($"/api/join-plans/{plan}", new { nama = "Target Kecil", target = 1_200_000 })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await OfTipeAsync(budi, "jp_tercapai")).Should().HaveCount(2);
        (await OfTipeAsync(ani, "jp_tercapai")).Should().HaveCount(2);

        // Lowering a target that is already reached is not a crossing.
        (await ani.Client.PutAsync($"/api/join-plans/{plan}", new { nama = "Target Kecil", target = 500_000 })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await OfTipeAsync(ani, "jp_tercapai")).Should().HaveCount(2);
    }

    [Fact]
    public async Task Undangan_OnRegister()
    {
        var ani = await _factory.UserAsync("Ani");
        var planA = await ani.Client.CreatePlanAsync("Plan A");
        var planB = await ani.Client.CreatePlanAsync("Plan B");
        var deleted = await ani.Client.CreatePlanAsync("Plan Hapus");
        var email = $"{Guid.NewGuid():N}@contoh.test";
        await NewCodeAsync(ani, planA);
        foreach (var plan in new[] { planA, planB, deleted })
        {
            await InviteViaApiAsync(ani, plan, email);
        }

        (await ani.Client.DeleteAsync($"/api/join-plans/{deleted}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var client = _factory.CreateClient();
        var response = await client.SendAsync(HttpMethod.Post, "/api/auth/register", new { email, password = "kata-sandi-panjang", name = "Eka" }, withCookie: false);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        client.Token = TestClient.CookieValue(response);
        var eka = new JoinPlanUser(client, Guid.Empty, email);

        var items = await OfTipeAsync(eka, "jp_undangan");

        items.Select(i => i.GetProperty("pesan").GetString()).Should().BeEquivalentTo(
            $"Ani mengundang kamu ke {await LabelAsync(ani, planA)}.", $"Ani mengundang kamu ke {await LabelAsync(ani, planB)}.");
        items.Should().OnlyContain(i => i.GetProperty("link").ValueKind == JsonValueKind.Null);
        (await ItemsAsync(ani)).Should().BeEmpty();
    }

    [Fact]
    public async Task Undangan_OnRegister_CappedAtRetentionLimit()
    {
        var ani = await _factory.UserAsync("Ani");
        var email = $"{Guid.NewGuid():N}@contoh.test";
        await _factory.WithDbAsync(ani.Id, async db =>
        {
            for (var i = 0; i < 205; i++)
            {
                var plan = new JoinPlan { OwnerUserId = ani.Id, Nama = $"P{i}", Target = 1000, CreatedAt = _factory.Clock.Now.AddMinutes(i), UpdatedAt = _factory.Clock.Now };
                db.JoinPlans.Add(plan);
                db.JoinPlanInvitedEmails.Add(new JoinPlanInvitedEmail { JoinPlanId = plan.Id, Email = email, CreatedAt = _factory.Clock.Now });
            }

            await db.SaveChangesAsync();
            return 0;
        });

        var client = _factory.CreateClient();
        var response = await client.SendAsync(HttpMethod.Post, "/api/auth/register", new { email, password = "kata-sandi-panjang", name = "Eka" }, withCookie: false);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        client.Token = TestClient.CookieValue(response);

        var eka = new JoinPlanUser(client, Guid.Empty, email);
        var unread = (await (await eka.Client.GetAsync("/api/notifications/unread-count")).ReadJsonAsync()).GetProperty("belumDibaca").GetInt32();
        unread.Should().Be(200);
        var pesan = await _factory.WithDbAsync(Guid.Empty, db => db.Notifications.IgnoreQueryFilters().AsNoTracking()
            .Where(n => n.Pesan.StartsWith("Ani mengundang kamu ke P")).Select(n => n.Pesan).ToListAsync());
        pesan.Should().Contain("Ani mengundang kamu ke P204.").And.NotContain("Ani mengundang kamu ke P0.");
    }

    [Fact]
    public async Task Undangan_NeverContainsCode()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        var code = await NewCodeAsync(ani, plan);
        await InviteViaApiAsync(ani, plan, budi.Email);

        var body = await (await budi.Client.GetAsync("/api/notifications")).Content.ReadAsStringAsync();

        body.Should().NotContain(code).And.NotContain("/gabung/");
        (await SingleAsync(budi, "jp_undangan")).GetProperty("link").ValueKind.Should().Be(JsonValueKind.Null);
        await NewCodeAsync(ani, plan);
        (await SingleAsync(budi, "jp_undangan")).GetProperty("link").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Undangan_AddRemoveAdd_LeavesExactlyOne()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();

        for (var i = 0; i < 5; i++)
        {
            var added = await ani.Client.PostAsync($"/api/join-plans/{plan}/emails", new { email = budi.Email });
            added.StatusCode.Should().Be(HttpStatusCode.Created);
            var id = (await added.ReadJsonAsync()).GetProperty("id").GetGuid();
            (await ani.Client.DeleteAsync($"/api/join-plans/{plan}/emails/{id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        (await OfTipeAsync(budi, "jp_undangan")).Should().HaveCount(1);
        var other = await ani.Client.CreatePlanAsync("Plan Lain");
        await InviteViaApiAsync(ani, other, budi.Email);
        (await OfTipeAsync(budi, "jp_undangan")).Should().HaveCount(2);
    }

    [Fact]
    public async Task Diubah_RenameUsesOldNameInLabel()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync("Nama Lama");
        var oldLabel = await LabelAsync(ani, plan);
        await _factory.AddMemberAsync(plan, budi.Id);

        (await ani.Client.PutAsync($"/api/join-plans/{plan}", new { nama = "Nama Baru", target = 5_000_000, emoji = "\U0001F3DD️", warna = "#22C55E" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        (await SingleAsync(budi, "jp_diubah")).GetProperty("pesan").GetString().Should().Be($"Ani mengubah {oldLabel}: nama menjadi Nama Baru.");
    }

    [Fact]
    public async Task Undangan_NotSentToMemberOrOnDuplicate()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        await InviteViaApiAsync(ani, plan, budi.Email);
        await InviteViaApiAsync(ani, plan, budi.Email.ToUpperInvariant());
        await InviteViaApiAsync(ani, plan, ani.Email);

        (await OfTipeAsync(budi, "jp_undangan")).Should().HaveCount(1);
        (await ItemsAsync(ani)).Should().BeEmpty();
    }

    [Fact]
    public async Task Notifications_OtherUser404()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        await InviteViaApiAsync(ani, plan, budi.Email);
        var id = (await SingleAsync(budi, "jp_undangan")).GetProperty("id").GetGuid();

        await (await ani.Client.PostAsync($"/api/notifications/{id}/read")).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await ani.Client.PostAsync($"/api/notifications/{Guid.NewGuid()}/read")).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        (await SingleAsync(budi, "jp_undangan")).GetProperty("dibaca").GetBoolean().Should().BeFalse();

        var anonymous = _factory.CreateClient();
        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Get, "/api/notifications"), (HttpMethod.Get, "/api/notifications/unread-count"),
                     (HttpMethod.Post, $"/api/notifications/{id}/read"), (HttpMethod.Post, "/api/notifications/read-all"),
                 })
        {
            await (await anonymous.SendAsync(method, path)).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        }
    }

    [Fact]
    public async Task ReadAll_UnreadCount_AndMarkRead()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        for (var i = 0; i < 3; i++)
        {
            var plan = await ani.Client.CreatePlanAsync($"Plan {i}");
            await InviteViaApiAsync(ani, plan, budi.Email);
        }

        (await (await budi.Client.GetAsync("/api/notifications/unread-count")).ReadJsonAsync()).GetProperty("belumDibaca").GetInt32().Should().Be(3);
        var items = await ItemsAsync(budi);
        (await budi.Client.PostAsync($"/api/notifications/{items[0].GetProperty("id").GetGuid()}/read")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await budi.Client.PostAsync($"/api/notifications/{items[0].GetProperty("id").GetGuid()}/read")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var list = await (await budi.Client.GetAsync("/api/notifications")).ReadJsonAsync();
        list.GetProperty("belumDibaca").GetInt32().Should().Be(2);
        list.GetProperty("items")[0].GetProperty("dibaca").GetBoolean().Should().BeTrue();

        (await budi.Client.PostAsync("/api/notifications/read-all")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await (await budi.Client.GetAsync("/api/notifications/unread-count")).ReadJsonAsync()).GetProperty("belumDibaca").GetInt32().Should().Be(0);
        (await ItemsAsync(budi)).Should().OnlyContain(i => i.GetProperty("dibaca").GetBoolean());
        (await ItemsAsync(ani)).Should().BeEmpty();
    }

    [Fact]
    public async Task List_LimitBoundsAndNewestFirst()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        for (var i = 0; i < 3; i++)
        {
            _factory.Clock.Advance(TimeSpan.FromMinutes(1));
            await InviteViaApiAsync(ani, await ani.Client.CreatePlanAsync($"Urut {i}"), budi.Email);
        }

        var all = await ItemsAsync(budi);
        all.Select(i => i.GetProperty("pesan").GetString()!).Should().SatisfyRespectively(
            first => first.Should().Contain("Urut 2"), second => second.Should().Contain("Urut 1"), third => third.Should().Contain("Urut 0"));
        (await ItemsAsync(budi, "?limit=1")).Should().HaveCount(1);
        (await ItemsAsync(budi, "?limit=50")).Should().HaveCount(3);
        foreach (var bad in new[] { "0", "51", "-1" })
        {
            var response = await budi.Client.GetAsync($"/api/notifications?limit={bad}");
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("limit", out _).Should().BeTrue();
        }
    }

    [Fact]
    public async Task Retention200()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var start = _factory.Clock.Now.AddDays(-10);
        await _factory.WithDbAsync(budi.Id, async db =>
        {
            for (var i = 0; i < 200; i++)
            {
                db.Notifications.Add(new Notification
                {
                    UserId = budi.Id, Tipe = NotificationTipe.JpGabung, Judul = "x", Pesan = $"lama {i}", CreatedAt = start.AddMinutes(i),
                    ReadAt = i >= 100 ? start.AddDays(1) : null,
                });
            }

            await db.SaveChangesAsync();
            return 0;
        });

        // Phase 1: the read rows are the newest ones; the oldest read row goes first even though older unread rows exist.
        await InviteViaApiAsync(ani, await ani.Client.CreatePlanAsync("Baru 1"), budi.Email);
        var rows = await _factory.WithDbAsync(budi.Id, db => db.Notifications.IgnoreQueryFilters().AsNoTracking().Where(n => n.UserId == budi.Id).ToListAsync());
        rows.Should().HaveCount(200);
        rows.Should().NotContain(n => n.Pesan == "lama 100");
        rows.Should().Contain(n => n.Pesan == "lama 0").And.Contain(n => n.Pesan == "lama 101");

        // Phase 2: with every row unread, the oldest overall goes.
        await _factory.WithDbAsync(budi.Id, db => db.Notifications.IgnoreQueryFilters().Where(n => n.UserId == budi.Id).ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, (DateTimeOffset?)null)));
        await InviteViaApiAsync(ani, await ani.Client.CreatePlanAsync("Baru 2"), budi.Email);
        rows = await _factory.WithDbAsync(budi.Id, db => db.Notifications.IgnoreQueryFilters().AsNoTracking().Where(n => n.UserId == budi.Id).ToListAsync());
        rows.Should().HaveCount(200);
        rows.Should().NotContain(n => n.Pesan == "lama 0");
        rows.Should().Contain(n => n.Pesan == "lama 1");
        rows.Count(n => n.Judul == "Undangan Join Plan").Should().Be(2);
    }

    [Fact]
    public async Task RolledBackEvent_NoNotification()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await UserWithSaldoAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        await _factory.AddMemberAsync(plan, budi.Id);
        await _factory.WithDbAsync(Guid.Empty, async db =>
        {
            await db.Database.ExecuteSqlRawAsync(
                "create or replace function fail_entry_insert() returns trigger as $$ begin raise exception 'forced failure'; end $$ language plpgsql");
            var createTrigger =
                $"create trigger fail_entry_{plan:N} before insert on join_plan_entries for each row when (new.join_plan_id = '{plan}') execute function fail_entry_insert()";
            await db.Database.ExecuteSqlRawAsync(createTrigger);
            return 0;
        });

        var response = await budi.Client.EntryAsync(plan, "setor", 100_000);

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        (await ItemsAsync(ani)).Should().BeEmpty();
        (await budi.Client.DetailAsync(plan)).GetProperty("riwayat").GetArrayLength().Should().Be(0);
    }
}

public sealed class JoinEmailLimitFixture : IAsyncLifetime
{
    public ApiFactory Factory { get; private set; } = null!;

    public async ValueTask InitializeAsync() => Factory = new ApiFactory(await PostgresFixture.CreateDatabaseAsync(), joinEmailAddLimit: 30);

    public async ValueTask DisposeAsync() => await Factory.DisposeAsync();
}

public sealed class JoinEmailRateLimitTests : IClassFixture<JoinEmailLimitFixture>
{
    private readonly ApiFactory _factory;

    public JoinEmailRateLimitTests(JoinEmailLimitFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(JoinPlanSeed.Today);
    }

    [Fact]
    public async Task AddEmail_31stInAnHour_Is429()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        for (var i = 0; i < 30; i++)
        {
            (await ani.Client.PostAsync($"/api/join-plans/{plan}/emails", new { email = $"orang{i}@example.com" })).StatusCode.Should().Be(HttpStatusCode.Created);
        }

        var limited = await ani.Client.PostAsync($"/api/join-plans/{plan}/emails", new { email = "orang30@example.com" });

        await limited.AssertProblemAsync(HttpStatusCode.TooManyRequests, "JOIN_PLAN_RATE_LIMITED");
        limited.Headers.RetryAfter.Should().NotBeNull();
        (await ani.Client.GetAsync($"/api/join-plans/{plan}/emails")).StatusCode.Should().Be(HttpStatusCode.OK);
        var budiPlan = await budi.Client.CreatePlanAsync("Budi");
        (await budi.Client.PostAsync($"/api/join-plans/{budiPlan}/emails", new { email = "y@example.com" })).StatusCode.Should().Be(HttpStatusCode.Created);
    }
}
