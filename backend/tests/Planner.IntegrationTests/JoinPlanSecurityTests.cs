using System.Net;
using Planner.Api.Http;

namespace Planner.IntegrationTests;

public sealed class JoinPlanBreakerFixture : IAsyncLifetime
{
    public ApiFactory Factory { get; private set; } = null!;

    public async ValueTask InitializeAsync() => Factory = new ApiFactory(await PostgresFixture.CreateDatabaseAsync(), invalidCodeLimit: 3);

    public async ValueTask DisposeAsync() => await Factory.DisposeAsync();
}

public sealed class JoinPlanBreakerTests : IClassFixture<JoinPlanBreakerFixture>
{
    private readonly ApiFactory _factory;

    public JoinPlanBreakerTests(JoinPlanBreakerFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(JoinPlanSeed.Today);
    }

    [Fact]
    public async Task InvalidCodesFromManyUsers_TripGlobalBreaker_ThenRecover()
    {
        var owner = await _factory.UserAsync("Ani");
        var plan = await owner.Client.CreatePlanAsync();
        var valid = (await (await owner.Client.PostAsync($"/api/join-plans/{plan}/invite")).ReadJsonAsync())
            .GetProperty("undangan").GetProperty("kode").GetString()!;
        var strangers = new List<JoinPlanUser>();
        for (var i = 0; i < 6; i++)
        {
            strangers.Add(await _factory.UserAsync($"Orang {i}"));
        }

        await _factory.InviteEmailAsync(plan, strangers[4].Email);

        for (var i = 0; i < 3; i++)
        {
            await (await strangers[i].Client.GetAsync("/api/gabung/ZZZZZZ")).AssertProblemAsync(HttpStatusCode.NotFound, "JOIN_PLAN_INVITE_INVALID");
        }

        var tripped = await strangers[4].Client.GetAsync($"/api/gabung/{valid}");
        await tripped.AssertProblemAsync(HttpStatusCode.TooManyRequests, "JOIN_PLAN_RATE_LIMITED");
        (await tripped.ReadJsonAsync()).GetProperty("retryAfterSeconds").GetInt32().Should().BeInRange(1, 60);
        await (await strangers[5].Client.PostAsync($"/api/gabung/{valid}", new { })).AssertProblemAsync(HttpStatusCode.TooManyRequests, "JOIN_PLAN_RATE_LIMITED");

        _factory.Clock.Advance(TimeSpan.FromSeconds(61));

        (await strangers[4].Client.GetAsync($"/api/gabung/{valid}")).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}

public sealed class JoinPlanNetworkLimitTests : IClassFixture<JoinPlanRateLimitFixture>
{
    private static int _network = 100;
    private readonly ApiFactory _factory;

    public JoinPlanNetworkLimitTests(JoinPlanRateLimitFixture fixture)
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
    public async Task Ipv6Slash48_SharedBudgetAcrossSlash64s()
    {
        var net = Interlocked.Increment(ref _network);
        var x = await LoginOnAsync($"2001:db8:{net:x}:1::1");
        var y = await LoginOnAsync($"2001:db8:{net:x}:2::1");
        var elsewhere = await LoginOnAsync($"2001:db8:{net + 5000:x}:1::1");

        for (var i = 0; i < 2; i++)
        {
            (await x.GetAsync("/api/gabung/K7MPQ2")).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await y.GetAsync("/api/gabung/K7MPQ2")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        await (await x.GetAsync("/api/gabung/K7MPQ2")).AssertProblemAsync(HttpStatusCode.TooManyRequests, "JOIN_PLAN_RATE_LIMITED");
        await (await y.GetAsync("/api/gabung/K7MPQ2")).AssertProblemAsync(HttpStatusCode.TooManyRequests, "JOIN_PLAN_RATE_LIMITED");
        (await elsewhere.GetAsync("/api/gabung/K7MPQ2")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}

public sealed class RequestLogPathTests
{
    [Theory]
    [InlineData("/api/gabung/K7MPQ2", "/api/gabung/***")]
    [InlineData("/api/gabung/k7mpq2/", "/api/gabung/***")]
    [InlineData("/API/Gabung/K7MPQ2", "/api/gabung/***")]
    [InlineData("/api/join-plans/abc/invite", "/api/join-plans/abc/invite")]
    [InlineData("/api/gabung", "/api/gabung")]
    [InlineData(null, "")]
    public void Mask_HidesInviteCodeOnly(string? path, string expected) => RequestLogPath.Mask(path).Should().Be(expected);
}

public sealed class JoinPlanBreakerBurstTests : IClassFixture<JoinPlanBreakerFixture>
{
    private readonly ApiFactory _factory;

    public JoinPlanBreakerBurstTests(JoinPlanBreakerFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(JoinPlanSeed.Today);
    }

    [Fact]
    public async Task ParallelInvalidBurst_NeverExceedsInvalidCodeLimit()
    {
        var users = new List<JoinPlanUser>();
        for (var i = 0; i < 20; i++)
        {
            users.Add(await _factory.UserAsync($"Orang {i}"));
        }

        var responses = await Task.WhenAll(users.Select((u, i) => i % 2 == 0
            ? u.Client.GetAsync("/api/gabung/ZZZZZZ")
            : u.Client.PostAsync("/api/gabung/ZZZZZZ", new { })));

        responses.Count(r => r.StatusCode == HttpStatusCode.NotFound).Should().Be(3);
        responses.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests).Should().Be(17);
    }
}

public sealed class JoinPlanLogFixture : IAsyncLifetime
{
    public ApiFactory Factory { get; private set; } = null!;

    public async ValueTask InitializeAsync() => Factory = new ApiFactory(await PostgresFixture.CreateDatabaseAsync(), logLevel: "Information");

    public async ValueTask DisposeAsync() => await Factory.DisposeAsync();
}

public sealed class JoinPlanLogMaskingTests : IClassFixture<JoinPlanLogFixture>
{
    private const string Code = "K7MPQ2";
    private readonly ApiFactory _factory;

    public JoinPlanLogMaskingTests(JoinPlanLogFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(JoinPlanSeed.Today);
    }

    [Fact]
    public async Task InviteCode_NeverAppearsInAnyLogEvent()
    {
        var user = await _factory.UserAsync("Ani");

        (await user.Client.GetAsync($"/api/gabung/{Code}/boom")).StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        (await user.Client.GetAsync($"/api/gabung/{Code}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await user.Client.PostAsync($"/api/gabung/{Code}", new { })).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var events = _factory.Logs.Events.ToList();
        events.Should().Contain(e => e.RenderMessage().Contains("Unhandled exception", StringComparison.Ordinal));
        events.Should().Contain(e => e.RenderMessage().Contains("/api/gabung/***", StringComparison.Ordinal));
        foreach (var e in events)
        {
            e.RenderMessage().Should().NotContain(Code);
            e.Properties.Values.Select(v => v.ToString()).Should().OnlyContain(v => !v.Contains(Code, StringComparison.Ordinal));
        }
    }
}

public sealed class MaskRequestPathEnricherTests
{
    [Fact]
    public void RewritesRequestPathProperty()
    {
        var logEvent = new Serilog.Events.LogEvent(
            DateTimeOffset.UtcNow, Serilog.Events.LogEventLevel.Information, null, new Serilog.Events.MessageTemplate("", []),
            [new Serilog.Events.LogEventProperty("RequestPath", new Serilog.Events.ScalarValue("/api/gabung/K7MPQ2"))]);

        new MaskRequestPathEnricher().Enrich(logEvent, new PlainPropertyFactory());

        ((Serilog.Events.ScalarValue)logEvent.Properties["RequestPath"]).Value.Should().Be("/api/gabung/***");
    }
}

internal sealed class PlainPropertyFactory : Serilog.Core.ILogEventPropertyFactory
{
    public Serilog.Events.LogEventProperty CreateProperty(string name, object? value, bool destructureObjects = false) =>
        new(name, new Serilog.Events.ScalarValue(value));
}
