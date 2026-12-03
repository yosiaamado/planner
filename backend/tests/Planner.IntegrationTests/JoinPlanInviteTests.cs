using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Planner.IntegrationTests;

public sealed class JoinPlanInviteTests : IClassFixture<ApiFixture>
{
    private const string Generic = "Kode undangan tidak valid, sudah tidak berlaku, atau email akunmu belum diundang.";
    private readonly ApiFactory _factory;

    public JoinPlanInviteTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(JoinPlanSeed.Today);
    }

    private static async Task<string> NewCodeAsync(TestClient owner, Guid plan)
    {
        var response = await owner.PostAsync($"/api/join-plans/{plan}/invite");
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.ReadJsonAsync()).GetProperty("undangan").GetProperty("kode").GetString()!;
    }

    private static async Task<(int Status, string? Code, string? Title, string? Detail)> ProblemOfAsync(HttpResponseMessage response)
    {
        var body = await response.ReadJsonAsync();
        return ((int)response.StatusCode, body.GetProperty("code").GetString(), body.GetProperty("title").GetString(), body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Create_ReturnsCodeAndExpiry()
    {
        var ani = await _factory.UserAsync("Ani");
        var plan = await ani.Client.CreatePlanAsync();

        var response = await ani.Client.PostAsync($"/api/join-plans/{plan}/invite");

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var undangan = (await response.ReadJsonAsync()).GetProperty("undangan");
        var kode = undangan.GetProperty("kode").GetString()!;
        Regex.IsMatch(kode, "^[23456789ABCDEFGHJKMNPQRSTUVWXYZ]{6}$").Should().BeTrue();
        undangan.GetProperty("path").GetString().Should().Be("/gabung/" + kode);
        undangan.GetProperty("kedaluwarsa").GetDateTimeOffset().UtcDateTime.Should().Be(_factory.Clock.Now.AddDays(7).UtcDateTime);
        var get = await (await ani.Client.GetAsync($"/api/join-plans/{plan}/invite")).ReadJsonAsync();
        get.GetProperty("undangan").GetProperty("kode").GetString().Should().Be(kode);
    }

    [Fact]
    public async Task Regenerate_InvalidatesOld()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        await _factory.InviteEmailAsync(plan, budi.Email);
        var oldCode = await NewCodeAsync(ani.Client, plan);
        var newCode = await NewCodeAsync(ani.Client, plan);

        await (await budi.Client.GetAsync($"/api/gabung/{oldCode}")).AssertProblemAsync(HttpStatusCode.NotFound, "JOIN_PLAN_INVITE_INVALID");
        (await budi.Client.GetAsync($"/api/gabung/{newCode}")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Deactivate_JoinFails()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        var code = await NewCodeAsync(ani.Client, plan);

        (await ani.Client.DeleteAsync($"/api/join-plans/{plan}/invite")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ani.Client.DeleteAsync($"/api/join-plans/{plan}/invite")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        await (await budi.Client.PostAsync($"/api/gabung/{code}", new { })).AssertProblemAsync(HttpStatusCode.NotFound, "JOIN_PLAN_INVITE_INVALID");
        var get = await (await ani.Client.GetAsync($"/api/join-plans/{plan}/invite")).ReadJsonAsync();
        get.GetProperty("undangan").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Invite_NonMember404_Member403_Anonymous401()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var cici = await _factory.UserAsync("Cici");
        var plan = await ani.Client.CreatePlanAsync();
        await _factory.AddMemberAsync(plan, budi.Id);
        var anonymous = _factory.CreateClient();
        var path = $"/api/join-plans/{plan}/invite";

        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Post, HttpMethod.Delete })
        {
            await (await cici.Client.SendAsync(method, path)).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
            await (await budi.Client.SendAsync(method, path)).AssertProblemAsync(HttpStatusCode.Forbidden, "JOIN_PLAN_FORBIDDEN");
            await (await anonymous.SendAsync(method, path)).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        }

        await (await anonymous.GetAsync("/api/gabung/K7MPQ2")).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }

    [Fact]
    public async Task Preview_ShowsOnlyPublicFields()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        await _factory.InviteEmailAsync(plan, budi.Email);
        await ani.Client.EntryAsync(plan, "setor", 1_500_000);
        var code = await NewCodeAsync(ani.Client, plan);

        var response = await budi.Client.GetAsync($"/api/gabung/{code.ToLowerInvariant()}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync();
        body.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("nama", "emoji", "warna", "pengundang", "sudahBergabung", "joinPlanId");
        body.GetProperty("pengundang").GetString().Should().Be("Ani");
        body.GetProperty("sudahBergabung").GetBoolean().Should().BeFalse();
        body.GetProperty("joinPlanId").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Join_Idempotent()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        await _factory.InviteEmailAsync(plan, budi.Email);
        var code = await NewCodeAsync(ani.Client, plan);

        var first = await budi.Client.PostAsync($"/api/gabung/{code}", new { });
        var second = await budi.Client.PostAsync($"/api/gabung/{code}", new { });

        first.StatusCode.Should().Be(HttpStatusCode.Created);
        second.StatusCode.Should().Be(HttpStatusCode.OK);
        (await second.ReadJsonAsync()).GetProperty("joinPlanId").GetGuid().Should().Be(plan);
        (await ani.Client.DetailAsync(plan)).GetProperty("jumlahAnggota").GetInt32().Should().Be(2);
        var preview = await (await budi.Client.GetAsync($"/api/gabung/{code}")).ReadJsonAsync();
        preview.GetProperty("sudahBergabung").GetBoolean().Should().BeTrue();
        preview.GetProperty("joinPlanId").GetGuid().Should().Be(plan);
    }

    [Fact]
    public async Task Join_WithoutBody_Works()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        await _factory.InviteEmailAsync(plan, budi.Email);
        var code = await NewCodeAsync(ani.Client, plan);

        (await budi.Client.PostAsync($"/api/gabung/{code}")).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task InvalidCodes_IdenticalError()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var codes = new List<string> { "ABC", "ZZZZZZ", "K7MPQ0" };

        var revokedPlan = await ani.Client.CreatePlanAsync();
        await _factory.InviteEmailAsync(revokedPlan, budi.Email);
        var revoked = await NewCodeAsync(ani.Client, revokedPlan);
        await ani.Client.DeleteAsync($"/api/join-plans/{revokedPlan}/invite");
        codes.Add(revoked);

        var deletedPlan = await ani.Client.CreatePlanAsync();
        await _factory.InviteEmailAsync(deletedPlan, budi.Email);
        var deleted = await NewCodeAsync(ani.Client, deletedPlan);
        await ani.Client.DeleteAsync($"/api/join-plans/{deletedPlan}");
        codes.Add(deleted);

        var expiredPlan = await ani.Client.CreatePlanAsync();
        await _factory.InviteEmailAsync(expiredPlan, budi.Email);
        var expired = await NewCodeAsync(ani.Client, expiredPlan);
        _factory.Clock.Advance(TimeSpan.FromDays(7) + TimeSpan.FromSeconds(1));
        codes.Add(expired);

        try
        {
            var seen = new HashSet<(int, string?, string?, string?)>();
            foreach (var code in codes)
            {
                seen.Add(await ProblemOfAsync(await budi.Client.GetAsync($"/api/gabung/{code}")));
                seen.Add(await ProblemOfAsync(await budi.Client.PostAsync($"/api/gabung/{code}", new { })));
            }

            seen.Should().ContainSingle().Which.Should().Be((404, "JOIN_PLAN_INVITE_INVALID", "Kode undangan tidak berlaku", Generic));
        }
        finally
        {
            _factory.Clock.Set(JoinPlanSeed.Today);
        }
    }

    [Fact]
    public async Task Join_Full_Returns409()
    {
        var ani = await _factory.UserAsync("Ani");
        var plan = await ani.Client.CreatePlanAsync();
        var code = await NewCodeAsync(ani.Client, plan);
        var lastUser = Guid.Empty;
        var lastMember = Guid.Empty;
        for (var i = 0; i < 19; i++)
        {
            var (id, _) = await _factory.CreateUserAsync(name: $"Anggota {i}");
            lastMember = await _factory.AddMemberAsync(plan, id);
            lastUser = id;
        }

        var extra = await _factory.UserAsync("Dewi");
        await _factory.InviteEmailAsync(plan, extra.Email);

        await (await extra.Client.PostAsync($"/api/gabung/{code}", new { })).AssertProblemAsync(HttpStatusCode.Conflict, "JOIN_PLAN_FULL");

        await _factory.WithDbAsync(lastUser, async db =>
        {
            var member = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.FirstAsync(db.JoinPlanMembers, m => m.Id == lastMember);
            member.Status = Planner.Domain.Entities.JoinPlanMemberStatus.Keluar;
            member.LeftAt = _factory.Clock.Now;
            await db.SaveChangesAsync();
            return 0;
        });

        (await extra.Client.PostAsync($"/api/gabung/{code}", new { })).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task ConcurrentJoins_RespectCap()
    {
        var ani = await _factory.UserAsync("Ani");
        var plan = await ani.Client.CreatePlanAsync();
        var code = await NewCodeAsync(ani.Client, plan);
        for (var i = 0; i < 18; i++)
        {
            var (id, _) = await _factory.CreateUserAsync(name: $"Anggota {i}");
            await _factory.AddMemberAsync(plan, id);
        }

        var joiners = new[] { await _factory.UserAsync("X1"), await _factory.UserAsync("X2"), await _factory.UserAsync("X3") };
        await _factory.InviteAsync(plan, joiners);

        var responses = await Task.WhenAll(joiners.Select(j => j.Client.PostAsync($"/api/gabung/{code}", new { })));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(2);
        (await ani.Client.DetailAsync(plan)).GetProperty("jumlahAnggota").GetInt32().Should().Be(20);
    }

    [Fact]
    public async Task Rejoin_AfterRemoval_CreatesNewMembership()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        await _factory.InviteEmailAsync(plan, budi.Email);
        var code = await NewCodeAsync(ani.Client, plan);
        (await budi.Client.PostAsync($"/api/gabung/{code}", new { })).StatusCode.Should().Be(HttpStatusCode.Created);
        var budiMember = (await budi.Client.DetailAsync(plan)).GetProperty("memberIdSaya").GetGuid();
        await budi.Client.EntryAsync(plan, "setor", 2_000_000);
        (await ani.Client.DeleteAsync($"/api/join-plans/{plan}/members/{budiMember}")).StatusCode.Should().Be(HttpStatusCode.OK);
        await _factory.InviteEmailAsync(plan, budi.Email);

        var rejoin = await budi.Client.PostAsync($"/api/gabung/{code}", new { });

        rejoin.StatusCode.Should().Be(HttpStatusCode.Created);
        var rows = (await ani.Client.DetailAsync(plan)).GetProperty("anggota").EnumerateArray()
            .Where(m => m.GetProperty("nama").GetString() == "Budi").ToList();
        rows.Should().HaveCount(2);
        rows.Single(m => m.GetProperty("status").GetString() == "dikeluarkan").GetProperty("totalSetor").GetInt64().Should().Be(2_000_000);
        rows.Single(m => m.GetProperty("status").GetString() == "aktif").GetProperty("saldo").GetInt64().Should().Be(0);
    }

    [Fact]
    public async Task Join_EmptyName_RequiresNamaTampilan()
    {
        var ani = await _factory.UserAsync("Ani");
        var blank = await _factory.UserAsync("");
        var plan = await ani.Client.CreatePlanAsync();
        await _factory.InviteEmailAsync(plan, blank.Email);
        var code = await NewCodeAsync(ani.Client, plan);

        var missing = await blank.Client.PostAsync($"/api/gabung/{code}", new { });

        missing.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await missing.ReadJsonAsync()).GetProperty("errors").TryGetProperty("namaTampilan", out _).Should().BeTrue();
        (await ani.Client.DetailAsync(plan)).GetProperty("jumlahAnggota").GetInt32().Should().Be(1);
        (await blank.Client.PostAsync($"/api/gabung/{code}", new { namaTampilan = "Budi" })).StatusCode.Should().Be(HttpStatusCode.Created);
        var me = await (await blank.Client.GetAsync("/api/auth/me")).ReadJsonAsync();
        me.GetProperty("user").GetProperty("name").GetString().Should().Be("Budi");
    }
}
