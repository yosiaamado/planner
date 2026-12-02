using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Planner.Api.Http;

namespace Planner.IntegrationTests;

public sealed class AuthTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public AuthTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    [Fact]
    public async Task Login_SetsSessionCookieAttributes()
    {
        var (_, email) = await _factory.CreateUserAsync();
        var client = _factory.CreateClient();

        var response = await client.LoginAsync(email, ApiFactory.DefaultPassword);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var cookie = TestClient.SetCookies(response).Should().ContainSingle().Subject;
        var lower = cookie.ToLowerInvariant();
        lower.Should().Contain("httponly").And.Contain("secure").And.Contain("samesite=lax")
            .And.Contain("path=/").And.Contain("max-age=2592000");
        TestClient.CookieValue(response)!.Length.Should().Be(43);
        var body = await response.ReadJsonAsync();
        body.GetProperty("user").GetProperty("email").GetString().Should().Be(email);
        body.GetProperty("user").GetProperty("name").GetString().Should().Be("Pemilik Contoh");
        body.GetProperty("user").GetProperty("id").GetGuid().Should().NotBeEmpty();
    }

    [Fact]
    public async Task Login_StoresOnlySha256Hash()
    {
        var (userId, email) = await _factory.CreateUserAsync();
        var client = _factory.CreateClient();
        await client.LoginAsync(email, ApiFactory.DefaultPassword);
        var token = client.Token!;

        var rows = await _factory.QueryAsync("select * from sessions where user_id = @id", ("id", userId));

        var row = rows.Should().ContainSingle().Subject;
        ((byte[])row["token_hash"]!).Should().Equal(SHA256.HashData(Encoding.ASCII.GetBytes(token)));
        foreach (var value in row.Values)
        {
            switch (value)
            {
                case string text:
                    text.Should().NotContain(token);
                    break;
                case byte[] bytes:
                    bytes.Should().NotEqual(Encoding.ASCII.GetBytes(token));
                    bytes.Should().NotEqual(Convert.FromBase64String(token.Replace('-', '+').Replace('_', '/') + "="));
                    break;
            }
        }
    }

    [Fact]
    public async Task Session_UsedEvery29Days_StaysValidPast30DaysTotal()
    {
        var client = await _factory.LoggedInClientAsync();

        _factory.Clock.Advance(TimeSpan.FromDays(29));
        (await client.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
        _factory.Clock.Advance(TimeSpan.FromDays(29));
        var response = await client.GetAsync("/api/auth/me");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        TestClient.SetCookies(response).Should().ContainSingle().Which.ToLowerInvariant().Should().Contain("max-age=2592000");
    }

    [Fact]
    public async Task Session_IdleExactly30Days_StillValid()
    {
        var client = await _factory.LoggedInClientAsync();

        _factory.Clock.Advance(TimeSpan.FromDays(30));

        (await client.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Session_IdleOver30Days_Returns401_ClearsCookie_AndRevokes()
    {
        var (userId, email) = await _factory.CreateUserAsync();
        var client = _factory.CreateClient();
        await client.LoginAsync(email, ApiFactory.DefaultPassword);

        _factory.Clock.Advance(TimeSpan.FromDays(30) + TimeSpan.FromMinutes(1));
        var response = await client.GetAsync("/api/auth/me");

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        TestClient.SetCookies(response).Should().ContainSingle().Which.ToLowerInvariant().Should().Contain("max-age=0");
        var rows = await _factory.QueryAsync("select revoked_at from sessions where user_id = @id", ("id", userId));
        rows.Should().ContainSingle().Which["revoked_at"].Should().NotBeNull().And.NotBe(DBNull.Value);
    }

    [Fact]
    public async Task Me_ReturnsUserAndSessionId()
    {
        var client = await _factory.LoggedInClientAsync();

        var response = await client.GetAsync("/api/auth/me");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync();
        body.GetProperty("user").GetProperty("name").GetString().Should().Be("Pemilik Contoh");
        body.GetProperty("sessionId").GetGuid().Should().NotBeEmpty();
    }

    [Fact]
    public async Task SlidingRefresh_After25h_ReissuesCookie_After23h_DoesNot()
    {
        var client = await _factory.LoggedInClientAsync();
        var token = client.Token!;

        _factory.Clock.Advance(TimeSpan.FromHours(23));
        var at23 = await client.GetAsync("/api/auth/me");
        at23.StatusCode.Should().Be(HttpStatusCode.OK);
        TestClient.SetCookies(at23).Should().BeEmpty();

        _factory.Clock.Advance(TimeSpan.FromHours(2));
        var at25 = await client.GetAsync("/api/auth/me");
        at25.StatusCode.Should().Be(HttpStatusCode.OK);
        var reissued = TestClient.SetCookies(at25).Should().ContainSingle().Subject;
        reissued.Should().StartWith($"dp_session={token};");
        reissued.ToLowerInvariant().Should().Contain("max-age=2592000");

        var immediately = await client.GetAsync("/api/auth/me");
        TestClient.SetCookies(immediately).Should().BeEmpty();
    }

    [Fact]
    public async Task RevokedSession_Returns401_ClearsCookie_NoReissue()
    {
        var client = await _factory.LoggedInClientAsync();
        (await client.PostAsync("/api/auth/logout")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        _factory.Clock.Advance(TimeSpan.FromHours(25));

        var response = await client.GetAsync("/api/auth/me");

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        var cookie = TestClient.SetCookies(response).Should().ContainSingle().Subject.ToLowerInvariant();
        cookie.Should().StartWith("dp_session=;").And.Contain("max-age=0").And.NotContain("2592000");
    }

    [Fact]
    public async Task UnknownToken_Returns401_ClearsCookie()
    {
        var client = _factory.CreateClient();
        client.Token = new string('a', 43);

        var response = await client.GetAsync("/api/auth/me");

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        TestClient.SetCookies(response).Should().ContainSingle().Which.ToLowerInvariant().Should().Contain("max-age=0");
    }

    [Fact]
    public async Task Unauthenticated_Api_401ProblemJson()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/settings");

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        TestClient.SetCookies(response).Should().BeEmpty();
    }

    [Fact]
    public async Task ApiResponses_CarryNoStoreAndNoSniff()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/settings");

        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        response.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");
    }

    [Fact]
    public async Task Health_IsAnonymous()
    {
        var client = _factory.CreateClient();

        (await client.GetAsync("/health")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("nobody@planner.test")]
    [InlineData(null)]
    public async Task Login_WrongCredentials_401InvalidCredentials(string? email)
    {
        var (_, existing) = await _factory.CreateUserAsync();
        var client = _factory.CreateClient();

        var response = await client.LoginAsync(email ?? existing, "wrong-password");

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "INVALID_CREDENTIALS");
        (await response.ReadJsonAsync()).GetProperty("detail").GetString().Should().Be("Email atau password salah.");
        TestClient.SetCookies(response).Should().BeEmpty();
    }

    [Fact]
    public async Task Login_EmailIsCaseAndWhitespaceInsensitive()
    {
        var (_, email) = await _factory.CreateUserAsync();
        var client = _factory.CreateClient();

        var response = await client.LoginAsync($"  {email.ToUpperInvariant()} ", ApiFactory.DefaultPassword);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Login_EmptyFields_400WithFieldErrors()
    {
        var client = _factory.CreateClient();

        var response = await client.LoginAsync("", "");

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        errors.TryGetProperty("email", out _).Should().BeTrue();
        errors.TryGetProperty("password", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Login_MalformedJson_400()
    {
        var client = _factory.CreateClient();
        using var content = new StringContent("{not json", Encoding.UTF8, "application/json");

        var response = await client.Http.PostAsync("/api/auth/login", content);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task SixthFailedLogin_Returns429()
    {
        var (_, email) = await _factory.CreateUserAsync();
        var client = _factory.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            (await client.LoginAsync(email, "wrong-password")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        var sixth = await client.LoginAsync(email, ApiFactory.DefaultPassword);

        await sixth.AssertProblemAsync(HttpStatusCode.TooManyRequests, "LOGIN_LOCKED");
        var body = await sixth.ReadJsonAsync();
        var retry = body.GetProperty("retryAfterSeconds").GetInt32();
        retry.Should().BeInRange(1, 900);
        sixth.Headers.RetryAfter!.Delta.Should().Be(TimeSpan.FromSeconds(retry));
        body.GetProperty("detail").GetString().Should().Be("Terlalu banyak percobaan login. Coba lagi dalam 15 menit.");

        _factory.Clock.Advance(TimeSpan.FromMinutes(15));
        (await client.LoginAsync(email, ApiFactory.DefaultPassword)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task LockedEmail_IsBlockedFromAnotherIp()
    {
        var (_, email) = await _factory.CreateUserAsync();
        var attacker = _factory.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            await attacker.LoginAsync(email, "wrong-password");
        }

        var owner = _factory.CreateClient();
        var response = await owner.LoginAsync(email, ApiFactory.DefaultPassword);

        await response.AssertProblemAsync(HttpStatusCode.TooManyRequests, "LOGIN_LOCKED");
    }

    [Fact]
    public async Task PerIpLimit_AcrossEmails()
    {
        var (_, email) = await _factory.CreateUserAsync();
        var client = _factory.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            (await client.LoginAsync($"ghost{i}-{Guid.NewGuid():N}@planner.test", "wrong-password")).StatusCode
                .Should().Be(HttpStatusCode.Unauthorized);
        }

        var response = await client.LoginAsync(email, ApiFactory.DefaultPassword);

        await response.AssertProblemAsync(HttpStatusCode.TooManyRequests, "LOGIN_LOCKED");
    }

    [Fact]
    public async Task SuccessfulLogin_ResetsFailureCounters()
    {
        var (_, email) = await _factory.CreateUserAsync();
        var client = _factory.CreateClient();
        for (var i = 0; i < 4; i++)
        {
            await client.LoginAsync(email, "wrong-password");
        }

        (await client.LoginAsync(email, ApiFactory.DefaultPassword)).StatusCode.Should().Be(HttpStatusCode.OK);
        for (var i = 0; i < 4; i++)
        {
            (await client.LoginAsync(email, "wrong-password")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
    }

    [Fact]
    public async Task ChangePassword_WrongCurrent_CountsTowardsThrottle()
    {
        var client = await _factory.LoggedInClientAsync();
        for (var i = 0; i < 5; i++)
        {
            (await client.PostAsync(
                "/api/auth/change-password",
                new { currentPassword = "wrong-password", newPassword = "a-new-long-password" })).StatusCode
                .Should().Be(HttpStatusCode.BadRequest);
        }

        var response = await client.PostAsync(
            "/api/auth/change-password",
            new { currentPassword = ApiFactory.DefaultPassword, newPassword = "a-new-long-password" });

        await response.AssertProblemAsync(HttpStatusCode.TooManyRequests, "LOGIN_LOCKED");
    }

    [Fact]
    public void XRealIp_IgnoredFromUntrustedPeer()
    {
        var resolver = new ClientIpResolver(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());

        resolver.Resolve(IPAddress.Parse("203.0.113.9"), "198.51.100.7").Should().Be("203.0.113.9");
        resolver.Resolve(IPAddress.Parse("10.0.0.5"), "198.51.100.7").Should().Be("198.51.100.7");
        resolver.Resolve(IPAddress.Parse("::ffff:172.18.0.3"), "198.51.100.7").Should().Be("198.51.100.7");
        resolver.Resolve(IPAddress.Parse("10.0.0.5"), "not-an-ip").Should().Be("10.0.0.5");
        resolver.Resolve(IPAddress.Parse("10.0.0.5"), null).Should().Be("10.0.0.5");
        resolver.Resolve(null, "198.51.100.7").Should().Be(ClientIpResolver.Unknown);
    }

    [Fact]
    public async Task XForwardedFor_IsIgnored()
    {
        var (_, email) = await _factory.CreateUserAsync();
        var client = _factory.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = JsonContent.Create(new { email = $"ghost{i}-{Guid.NewGuid():N}@planner.test", password = "wrong-password" }),
            };
            request.Headers.Add("X-Forwarded-For", $"192.0.2.{i + 1}");
            (await client.Http.SendAsync(request)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        (await client.LoginAsync(email, ApiFactory.DefaultPassword)).StatusCode.Should().Be((HttpStatusCode)429);
    }

    [Fact]
    public async Task Login_RecordsDeviceAndIp()
    {
        var (userId, email) = await _factory.CreateUserAsync();
        var client = _factory.CreateClient(ip: "198.51.100.77");
        await client.LoginAsync(email, ApiFactory.DefaultPassword);

        var row = (await _factory.QueryAsync("select user_agent, ip_terakhir from sessions where user_id = @id", ("id", userId))).Single();

        row["ip_terakhir"].Should().Be("198.51.100.77");
        ((string)row["user_agent"]!).Should().Contain("Chrome/120");
    }
}
