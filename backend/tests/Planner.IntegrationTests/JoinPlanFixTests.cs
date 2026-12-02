using System.Net;
using System.Text.Json;

namespace Planner.IntegrationTests;

public sealed class JoinPlanFixTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public JoinPlanFixTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(JoinPlanSeed.Today);
    }

    [Fact]
    public async Task BlankWarnaAndEmoji_AreStoredAsNull()
    {
        var ani = await _factory.UserAsync("Ani");

        var created = await ani.Client.PostAsync("/api/join-plans", new { nama = "Motor", target = 1_000_000, emoji = "", warna = "" });

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await created.ReadJsonAsync();
        body.GetProperty("warna").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("emoji").ValueKind.Should().Be(JsonValueKind.Null);
        var plan = body.GetProperty("id").GetGuid();
        var updated = await ani.Client.PutAsync($"/api/join-plans/{plan}", new { nama = "Motor", target = 1_000_000, emoji = " ", warna = "  " });
        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        (await updated.ReadJsonAsync()).GetProperty("warna").ValueKind.Should().Be(JsonValueKind.Null);
        var bad = await ani.Client.PostAsync("/api/join-plans", new { nama = "Motor", target = 1, warna = "red" });
        bad.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task IdempotencyKey_ReusedAcrossPlans_NeverServerError()
    {
        var ani = await _factory.UserAsync("Ani");
        var planA = await ani.Client.CreatePlanAsync("A");
        var planB = await ani.Client.CreatePlanAsync("B");
        var key = Guid.NewGuid();
        var second = _factory.CreateClient();
        second.Token = ani.Client.Token;

        var responses = await Task.WhenAll(ani.Client.EntryAsync(planA, "setor", 1_000, key: key), second.EntryAsync(planB, "setor", 1_000, key: key));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        var rejected = responses.Single(r => r.StatusCode != HttpStatusCode.Created);
        rejected.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await rejected.ReadJsonAsync()).GetProperty("errors").TryGetProperty("idempotencyKey", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Riwayat_NewestEndedMembershipFirst()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var older = await ani.Client.CreatePlanAsync("Lama");
        var newer = await ani.Client.CreatePlanAsync("Baru");
        await _factory.AddMemberAsync(older, budi.Id);
        await _factory.AddMemberAsync(newer, budi.Id);
        await budi.Client.EntryAsync(older, "setor", 100);
        await budi.Client.EntryAsync(newer, "setor", 200);
        (await budi.Client.PostAsync($"/api/join-plans/{older}/keluar")).StatusCode.Should().Be(HttpStatusCode.OK);
        _factory.Clock.Advance(TimeSpan.FromDays(2));
        (await budi.Client.PostAsync($"/api/join-plans/{newer}/keluar")).StatusCode.Should().Be(HttpStatusCode.OK);

        var list = await (await budi.Client.GetAsync("/api/join-plans")).ReadJsonAsync();

        list.GetProperty("riwayat").EnumerateArray().Select(r => r.GetProperty("nama").GetString()).Should().Equal("Baru", "Lama");
        _factory.Clock.Set(JoinPlanSeed.Today);
    }
}
