using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Planner.Application.Auth;
using Planner.Infrastructure.Security;

namespace Planner.IntegrationTests;

public sealed class LoginConcurrencyTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public LoginConcurrencyTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private sealed class ProbeHasher(int holdMs) : IPasswordHasher
    {
        private readonly Argon2idPasswordHasher _inner = new();
        private int _verifies;
        private int _inFlight;
        private int _peak;

        public int Verifies => _verifies;

        public int Peak => _peak;

        public string Hash(string password) => _inner.Hash(password);

        public bool Verify(string password, string phc)
        {
            Interlocked.Increment(ref _verifies);
            var now = Interlocked.Increment(ref _inFlight);
            int seen;
            while (now > (seen = Volatile.Read(ref _peak)) && Interlocked.CompareExchange(ref _peak, now, seen) != seen)
            {
            }

            try
            {
                Thread.Sleep(holdMs);
                return _inner.Verify(password, phc);
            }
            finally
            {
                Interlocked.Decrement(ref _inFlight);
            }
        }
    }

    private (WebApplicationFactory<Program> Factory, ProbeHasher Hasher) WithProbe(int holdMs)
    {
        var probe = new ProbeHasher(holdMs);
        var factory = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPasswordHasher>();
            services.AddSingleton<IPasswordHasher>(probe);
        }));
        return (factory, probe);
    }

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient http, string email, string password, string ip, string path = "/api/auth/login")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(new { email, password }) };
        request.Headers.Add("Origin", ApiFactory.Origin);
        request.Headers.Add("X-Real-IP", ip);
        return await http.SendAsync(request);
    }

    [Fact]
    public async Task ParallelWrongPasswords_AtMostFiveReachTheHasher_RestAreLocked()
    {
        var (_, email) = await _factory.CreateUserAsync();
        var (factory, probe) = WithProbe(holdMs: 150);
        using var _ = factory;
        var http = factory.CreateClient();
        var ip = ApiFactory.NextIp();

        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(() => LoginAsync(http, email, "wrong-password", ip))));

        responses.Count(r => r.StatusCode == HttpStatusCode.Unauthorized).Should().BeLessThanOrEqualTo(LoginThrottle.MaxFailures);
        responses.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests).Should().BeGreaterThanOrEqualTo(15);
        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Unauthorized || r.StatusCode == HttpStatusCode.TooManyRequests);
        probe.Verifies.Should().BeLessThanOrEqualTo(LoginThrottle.MaxFailures);
        foreach (var locked in responses.Where(r => r.StatusCode == HttpStatusCode.TooManyRequests))
        {
            (await locked.ReadJsonAsync()).GetProperty("code").GetString().Should().Be("LOGIN_LOCKED");
        }
    }

    [Fact]
    public async Task ParallelLogins_AreCappedAtFourConcurrentHashes_ExtraGet429WithRetryAfter()
    {
        var (factory, probe) = WithProbe(holdMs: 800);
        using var _ = factory;
        var http = factory.CreateClient();

        var responses = await Task.WhenAll(Enumerable.Range(0, 12)
            .Select(i => Task.Run(() => LoginAsync(http, $"ghost{i}-{Guid.NewGuid():N}@planner.test", "wrong-password", ApiFactory.NextIp()))));

        probe.Peak.Should().BeLessThanOrEqualTo(4);
        var rejected = responses.Where(r => r.StatusCode == HttpStatusCode.TooManyRequests).ToList();
        rejected.Should().NotBeEmpty();
        foreach (var response in rejected)
        {
            await response.AssertProblemAsync(HttpStatusCode.TooManyRequests, "LOGIN_LOCKED");
            response.Headers.RetryAfter.Should().NotBeNull();
        }

        responses.Count(r => r.StatusCode == HttpStatusCode.Unauthorized).Should().Be(probe.Verifies);
    }

    [Fact]
    public async Task ParallelLogins_OnTrailingSlashPath_AreStillCappedAtFourConcurrentHashes()
    {
        var (factory, probe) = WithProbe(holdMs: 800);
        using var _ = factory;
        var http = factory.CreateClient();

        var responses = await Task.WhenAll(Enumerable.Range(0, 12).Select(i => Task.Run(() =>
            LoginAsync(http, $"ghost{i}-{Guid.NewGuid():N}@planner.test", "wrong-password", ApiFactory.NextIp(), "/api/auth/login/"))));

        probe.Peak.Should().BeLessThanOrEqualTo(4);
        responses.Should().Contain(r => r.StatusCode == HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task ChangePassword_IsNotBlockedByAttackerFillingTheEmailBucket()
    {
        var (_, email) = await _factory.CreateUserAsync();
        var owner = _factory.CreateClient();
        (await owner.LoginAsync(email, ApiFactory.DefaultPassword)).StatusCode.Should().Be(HttpStatusCode.OK);

        var attacker = _factory.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            (await attacker.LoginAsync(email, "wrong-password")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        (await _factory.CreateClient().LoginAsync(email, ApiFactory.DefaultPassword)).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        var response = await owner.PostAsync(
            "/api/auth/change-password", new { currentPassword = ApiFactory.DefaultPassword, newPassword = "a-brand-new-password" });

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
