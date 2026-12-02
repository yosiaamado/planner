using System.Net;

namespace Planner.IntegrationTests;

public sealed class JoinPlanConcurrencyTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public JoinPlanConcurrencyTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(JoinPlanSeed.Today);
    }

    [Fact]
    public async Task ConcurrentWithdrawals_NeverNegative()
    {
        var ani = await _factory.UserAsync("Ani");
        var plan = await ani.Client.CreatePlanAsync();
        (await ani.Client.EntryAsync(plan, "setor", 1_500_000)).StatusCode.Should().Be(HttpStatusCode.Created);
        var clients = Enumerable.Range(0, 10).Select(_ => _factory.CreateClient()).ToList();
        foreach (var client in clients)
        {
            client.Token = ani.Client.Token;
        }

        var responses = await Task.WhenAll(clients.Select(c => c.EntryAsync(plan, "tarik", 500_000)));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(3);
        responses.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity).Should().Be(7);
        (await ani.Client.DetailAsync(plan)).GetProperty("saldoSaya").GetInt64().Should().Be(0);
    }

    [Fact]
    public async Task ConcurrentDoubleSubmit_OneEntry()
    {
        var ani = await _factory.UserAsync("Ani");
        var plan = await ani.Client.CreatePlanAsync();
        var key = Guid.NewGuid();
        var clients = Enumerable.Range(0, 5).Select(_ => _factory.CreateClient()).ToList();
        foreach (var client in clients)
        {
            client.Token = ani.Client.Token;
        }

        var responses = await Task.WhenAll(clients.Select(c => c.EntryAsync(plan, "setor", 1_000, key: key)));

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Created || r.StatusCode == HttpStatusCode.OK);
        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        var ids = await Task.WhenAll(responses.Select(async r => (await r.ReadJsonAsync()).GetProperty("id").GetGuid()));
        ids.Distinct().Should().HaveCount(1);
        (await ani.Client.DetailAsync(plan)).GetProperty("riwayat").GetArrayLength().Should().Be(1);
    }
}
