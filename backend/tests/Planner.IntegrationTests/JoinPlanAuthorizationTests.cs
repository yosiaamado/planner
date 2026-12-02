using System.Net;

namespace Planner.IntegrationTests;

public sealed class JoinPlanAuthorizationTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public JoinPlanAuthorizationTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(JoinPlanSeed.Today);
    }

    private sealed record Scene(JoinPlanUser Ani, JoinPlanUser Budi, JoinPlanUser Cici, Guid Plan, Guid BudiMember, Guid AniEntry);

    private async Task<Scene> SceneAsync()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var cici = await _factory.UserAsync("Cici");
        var plan = await ani.Client.CreatePlanAsync();
        var budiMember = await _factory.AddMemberAsync(plan, budi.Id);
        var entry = (await (await ani.Client.EntryAsync(plan, "setor", 1_500_000)).ReadJsonAsync()).GetProperty("id").GetGuid();
        return new Scene(ani, budi, cici, plan, budiMember, entry);
    }

    private static IEnumerable<(HttpMethod Method, string Path, object? Body)> Endpoints(Scene s)
    {
        var plan = $"/api/join-plans/{s.Plan}";
        yield return (HttpMethod.Get, plan, null);
        yield return (HttpMethod.Put, plan, new { nama = "X", target = 10 });
        yield return (HttpMethod.Delete, plan, null);
        yield return (HttpMethod.Post, $"{plan}/entries", new { tipe = "setor", nominal = 100, idempotencyKey = Guid.NewGuid() });
        yield return (HttpMethod.Delete, $"{plan}/entries/{s.AniEntry}", null);
        yield return (HttpMethod.Post, $"{plan}/keluar", null);
        yield return (HttpMethod.Delete, $"{plan}/members/{s.BudiMember}", null);
    }

    [Fact]
    public async Task NonMember_AllEndpoints_404()
    {
        var s = await SceneAsync();

        foreach (var (method, path, body) in Endpoints(s))
        {
            await (await s.Cici.Client.SendAsync(method, path, body)).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        }

        (await s.Ani.Client.DetailAsync(s.Plan)).GetProperty("total").GetInt64().Should().Be(1_500_000);
    }

    [Theory]
    [InlineData("leave")]
    [InlineData("removed")]
    [InlineData("plan-deleted")]
    public async Task FormerMembers_LoseAccessEverywhere(string how)
    {
        var s = await SceneAsync();
        var ended = how switch
        {
            "leave" => await s.Budi.Client.PostAsync($"/api/join-plans/{s.Plan}/keluar"),
            "removed" => await s.Ani.Client.DeleteAsync($"/api/join-plans/{s.Plan}/members/{s.BudiMember}"),
            _ => await s.Ani.Client.DeleteAsync($"/api/join-plans/{s.Plan}"),
        };
        ended.IsSuccessStatusCode.Should().BeTrue();

        foreach (var (method, path, body) in Endpoints(s))
        {
            await (await s.Budi.Client.SendAsync(method, path, body)).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        }
    }

    [Fact]
    public async Task Member_OwnerActions_403()
    {
        var s = await SceneAsync();

        await (await s.Budi.Client.PutAsync($"/api/join-plans/{s.Plan}", new { nama = "X", target = 10 })).AssertProblemAsync(HttpStatusCode.Forbidden, "JOIN_PLAN_FORBIDDEN");
        await (await s.Budi.Client.DeleteAsync($"/api/join-plans/{s.Plan}")).AssertProblemAsync(HttpStatusCode.Forbidden, "JOIN_PLAN_FORBIDDEN");
        await (await s.Budi.Client.DeleteAsync($"/api/join-plans/{s.Plan}/members/{s.BudiMember}")).AssertProblemAsync(HttpStatusCode.Forbidden, "JOIN_PLAN_FORBIDDEN");
        (await s.Ani.Client.DetailAsync(s.Plan)).GetProperty("nama").GetString().Should().Be("Liburan Bali");
    }

    [Fact]
    public async Task Member_InvalidBodyOnOwnerAction_Is400Before403()
    {
        var s = await SceneAsync();

        var response = await s.Cici.Client.PutAsync($"/api/join-plans/{s.Plan}", new { nama = "", target = 0 });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Unauthenticated_401()
    {
        var s = await SceneAsync();
        var anonymous = _factory.CreateClient();

        foreach (var (method, path, body) in Endpoints(s))
        {
            await (await anonymous.SendAsync(method, path, body)).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        }

        await (await anonymous.GetAsync("/api/join-plans")).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        await (await anonymous.PostAsync("/api/join-plans", new { nama = "X", target = 10 })).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }

    [Fact]
    public async Task CannotTouchOtherMembersEntries()
    {
        var s = await SceneAsync();

        var response = await s.Budi.Client.DeleteAsync($"/api/join-plans/{s.Plan}/entries/{s.AniEntry}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await s.Ani.Client.DetailAsync(s.Plan)).GetProperty("riwayat").GetArrayLength().Should().Be(1);

        var spoofed = await s.Budi.Client.PostAsync(
            $"/api/join-plans/{s.Plan}/entries",
            new { tipe = "setor", nominal = 100, idempotencyKey = Guid.NewGuid(), userId = s.Ani.Id, memberId = Guid.NewGuid() });
        spoofed.StatusCode.Should().Be(HttpStatusCode.Created);
        var detail = await s.Ani.Client.DetailAsync(s.Plan);
        detail.Member("Budi").GetProperty("saldo").GetInt64().Should().Be(100);
        detail.Member("Ani").GetProperty("saldo").GetInt64().Should().Be(1_500_000);
    }

    [Fact]
    public async Task EntryOfAnotherPlan_Returns404()
    {
        var s = await SceneAsync();
        var otherPlan = await s.Ani.Client.CreatePlanAsync("Lain");

        (await s.Ani.Client.DeleteAsync($"/api/join-plans/{otherPlan}/entries/{s.AniEntry}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeletedPlan_404()
    {
        var s = await SceneAsync();
        (await s.Ani.Client.DeleteAsync($"/api/join-plans/{s.Plan}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await s.Ani.Client.GetAsync($"/api/join-plans/{s.Plan}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await s.Ani.Client.EntryAsync(s.Plan, "setor", 100)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await s.Ani.Client.DeleteAsync($"/api/join-plans/{s.Plan}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
