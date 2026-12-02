using System.Net;

namespace Planner.IntegrationTests;

public sealed class JoinPlanRateLimitFixture : IAsyncLifetime
{
    public ApiFactory Factory { get; private set; } = null!;

    public async ValueTask InitializeAsync() => Factory = new ApiFactory(await PostgresFixture.CreateDatabaseAsync(), joinCodeAttemptLimit: 10, joinCodeNetworkLimit: 4);

    public async ValueTask DisposeAsync() => await Factory.DisposeAsync();
}

public sealed class JoinPlanRateLimitTests : IClassFixture<JoinPlanRateLimitFixture>
{
    private const string Code = "K7MPQ2";
    private readonly ApiFactory _factory;

    public JoinPlanRateLimitTests(JoinPlanRateLimitFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(JoinPlanSeed.Today);
    }

    private async Task<TestClient> LoginOnAsync(string ip)
    {
        var (_, email) = await _factory.CreateUserAsync();
        var client = _factory.CreateClient(ip);
        (await client.LoginAsync(email, ApiFactory.DefaultPassword)).StatusCode.Should().Be(HttpStatusCode.OK);
        return client;
    }

    [Fact]
    public async Task PerUser_11thAttempt_429()
    {
        var client = await LoginOnAsync(ApiFactory.NextIp());

        for (var i = 0; i < 10; i++)
        {
            var response = i % 2 == 0
                ? await client.GetAsync($"/api/gabung/{Code}")
                : await client.PostAsync($"/api/gabung/{Code}", new { });
            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        var limited = await client.GetAsync($"/api/gabung/{Code}");

        await limited.AssertProblemAsync(HttpStatusCode.TooManyRequests, "JOIN_PLAN_RATE_LIMITED");
        (await limited.ReadJsonAsync()).GetProperty("retryAfterSeconds").GetInt32().Should().BeGreaterThan(0);
        limited.Headers.RetryAfter.Should().NotBeNull();
    }

    [Fact]
    public async Task PerIp_SharedAcrossUsers_429()
    {
        var ip = ApiFactory.NextIp();
        var x = await LoginOnAsync(ip);
        var y = await LoginOnAsync(ip);

        for (var i = 0; i < 5; i++)
        {
            (await x.GetAsync($"/api/gabung/{Code}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await y.GetAsync($"/api/gabung/{Code}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        await (await y.GetAsync($"/api/gabung/{Code}")).AssertProblemAsync(HttpStatusCode.TooManyRequests, "JOIN_PLAN_RATE_LIMITED");
        await (await x.PostAsync($"/api/gabung/{Code}", new { })).AssertProblemAsync(HttpStatusCode.TooManyRequests, "JOIN_PLAN_RATE_LIMITED");
    }

    [Fact]
    public async Task Unauthenticated_Is401_NotCounted()
    {
        var ip = ApiFactory.NextIp();
        var anonymous = _factory.CreateClient(ip);
        for (var i = 0; i < 12; i++)
        {
            await (await anonymous.GetAsync($"/api/gabung/{Code}")).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        }

        var client = await LoginOnAsync(ip);

        for (var i = 0; i < 10; i++)
        {
            (await client.GetAsync($"/api/gabung/{Code}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }
    }
}
