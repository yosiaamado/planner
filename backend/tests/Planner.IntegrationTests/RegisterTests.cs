using System.Net;

namespace Planner.IntegrationTests;

public sealed class RegisterTests : IClassFixture<ApiFixture>
{
    private const string Password = "kata-sandi-panjang";

    private readonly ApiFactory _factory;

    public RegisterTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@contoh.test";

    private static Task<HttpResponseMessage> RegisterAsync(
        TestClient client, string email, string password = Password, string? name = "Budi Contoh", string? website = null) =>
        client.SendAsync(HttpMethod.Post, "/api/auth/register", new { email, password, name, website }, withCookie: false);

    private async Task<(TestClient Client, string Email)> RegisteredClientAsync(string? email = null)
    {
        email ??= NewEmail();
        var client = _factory.CreateClient();
        var response = await RegisterAsync(client, email);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        client.Token = TestClient.CookieValue(response);
        return (client, email);
    }

    private async Task<long> CountUsersAsync(string emailNormalized) =>
        (long)(await _factory.QueryAsync("select count(*) as n from users where email_normalized = @e", ("e", emailNormalized)))[0]["n"]!;

    [Fact]
    public async Task Register_CreatesAccount_SetsCookie_AndSettingsIs200()
    {
        var email = NewEmail();
        var client = _factory.CreateClient();

        var response = await RegisterAsync(client, email);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var cookie = TestClient.SetCookies(response).Should().ContainSingle().Subject.ToLowerInvariant();
        cookie.Should().Contain("httponly").And.Contain("secure").And.Contain("samesite=lax")
            .And.Contain("path=/").And.Contain("max-age=34560000");
        var user = (await response.ReadJsonAsync()).GetProperty("user");
        user.GetProperty("email").GetString().Should().Be(email);
        user.GetProperty("name").GetString().Should().Be("Budi Contoh");
        user.GetProperty("id").GetGuid().Should().NotBeEmpty();
        client.Token = TestClient.CookieValue(response);
        (await client.GetAsync("/api/settings")).StatusCode.Should().Be(HttpStatusCode.OK);
        var me = await (await client.GetAsync("/api/auth/me")).ReadJsonAsync();
        me.GetProperty("user").GetProperty("email").GetString().Should().Be(email);
    }

    [Fact]
    public async Task Register_ProvisionsStarterPlatforms()
    {
        var (client, _) = await RegisteredClientAsync();

        var platforms = await (await client.GetAsync("/api/platforms")).ReadJsonAsync();

        platforms.EnumerateArray()
            .Select(p => (p.GetProperty("name").GetString(), p.GetProperty("jenis").GetString(), p.GetProperty("sortOrder").GetInt32()))
            .OrderBy(p => p.Item3)
            .Should().Equal(
                ("Gaji", "pemasukan", 1),
                ("Pemasukan lain", "pemasukan_tambahan", 2),
                ("Kos", "pengeluaran_rutin", 3),
                ("Biaya hidup", "pengeluaran_rutin", 4),
                ("Pengeluaran lain", "pengeluaran_rutin", 5));
    }

    [Fact]
    public async Task Register_ProvisionsDailyDefaultsAndLinks()
    {
        var (client, _) = await RegisteredClientAsync();

        var categories = await (await client.GetAsync("/api/daily/categories")).ReadJsonAsync();
        var links = await (await client.GetAsync("/api/daily/links")).ReadJsonAsync();

        categories.GetArrayLength().Should().Be(8);
        links.GetProperty("expense").GetProperty("name").GetString().Should().Be("Biaya hidup");
        links.GetProperty("income").GetProperty("name").GetString().Should().Be("Pemasukan lain");
    }

    [Fact]
    public async Task Register_PersistsSettingsRow()
    {
        var (_, email) = await RegisteredClientAsync();

        var rows = await _factory.QueryAsync(
            "select s.bulan_mulai_rencana, s.tanggal_saldo_awal from settings s join users u on u.id = s.user_id where u.email_normalized = @e",
            ("e", email.ToLowerInvariant()));

        var row = rows.Should().ContainSingle().Subject;
        row["bulan_mulai_rencana"].Should().Be(new DateOnly(2026, 12, 1));
        row["tanggal_saldo_awal"].Should().Be(DateOnly.FromDateTime(TestClock.Start.DateTime));
    }

    [Fact]
    public async Task Register_DuplicateEmail_CaseInsensitive_Returns409()
    {
        var local = Guid.NewGuid().ToString("N");
        await RegisteredClientAsync($"{local}X@contoh.test");

        var response = await RegisterAsync(_factory.CreateClient(), $" {local}x@CONTOH.test ", name: "Orang Lain");

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "EMAIL_TAKEN");
        var raw = await response.Content.ReadAsStringAsync();
        raw.Should().NotContain("Budi Contoh").And.NotContain("Orang Lain");
        (await CountUsersAsync($"{local}x@contoh.test")).Should().Be(1);
    }

    [Fact]
    public async Task Register_ParallelSameEmail_OneCreatedOtherConflict()
    {
        var email = NewEmail();
        var clients = Enumerable.Range(0, 2).Select(_ => _factory.CreateClient()).ToList();

        var responses = await Task.WhenAll(clients.Select(c => Task.Run(() => RegisterAsync(c, email))));

        responses.Select(r => r.StatusCode).Order().Should().Equal(HttpStatusCode.Created, HttpStatusCode.Conflict);
        (await CountUsersAsync(email)).Should().Be(1);
    }

    [Fact]
    public async Task Register_RateLimitedPerIp()
    {
        var client = _factory.CreateClient(ApiFactory.NextIp());

        for (var i = 0; i < 5; i++)
        {
            (await RegisterAsync(client, NewEmail(), password: "pendek")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        var limited = await RegisterAsync(client, NewEmail());
        await limited.AssertProblemAsync(HttpStatusCode.TooManyRequests, "REGISTER_RATE_LIMITED");
        (await limited.ReadJsonAsync()).GetProperty("retryAfterSeconds").GetInt32().Should().Be(3600);
        limited.Headers.RetryAfter.Should().NotBeNull();
        (await RegisterAsync(_factory.CreateClient(), NewEmail())).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Register_WithoutOrigin_Returns403()
    {
        var email = NewEmail();
        using var raw = _factory.CreateRawClient();

        var response = await new TestClient(raw).SendAsync(HttpMethod.Post, "/api/auth/register", new { email, password = Password });

        await response.AssertProblemAsync(HttpStatusCode.Forbidden, "CSRF_REJECTED");
        (await CountUsersAsync(email)).Should().Be(0);
    }

    [Fact]
    public async Task Register_ShortPassword_Returns400()
    {
        var response = await RegisterAsync(_factory.CreateClient(), NewEmail(), password: "sembilan9");

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("password", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Register_Honeypot_Returns400_NoUser()
    {
        var email = NewEmail();

        var response = await RegisterAsync(_factory.CreateClient(), email, website: "https://spam.test");

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.Content.ReadAsStringAsync()).Should().NotContain("website");
        (await CountUsersAsync(email)).Should().Be(0);
    }

    [Fact]
    public async Task Register_PasswordHashedArgon2id()
    {
        var (_, email) = await RegisteredClientAsync();

        var rows = await _factory.QueryAsync("select password_hash from users where email_normalized = @e", ("e", email));

        ((string)rows.Single()["password_hash"]!).Should().StartWith("$argon2id$");
        (await _factory.CreateClient().LoginAsync(email, Password)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Register_BlankName_DefaultsToEmailLocalPart()
    {
        var local = Guid.NewGuid().ToString("N");

        var response = await RegisterAsync(_factory.CreateClient(), $"{local}@contoh.test", name: "   ");

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await response.ReadJsonAsync()).GetProperty("user").GetProperty("name").GetString().Should().Be(local);
    }
    [Theory]
    [InlineData("bukan-email")]
    [InlineData("@contoh.test")]
    [InlineData("a b@contoh.test")]
    [InlineData("a@@contoh.test")]
    [InlineData("a@contoh")]
    [InlineData("a@.contoh.test")]
    [InlineData("")]
    public async Task Register_InvalidEmail_Returns400WithEmailError(string email)
    {
        var response = await RegisterAsync(_factory.CreateClient(), email);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("email", out _).Should().BeTrue();
    }

    [Theory]
    [InlineData(10, HttpStatusCode.Created)]
    [InlineData(128, HttpStatusCode.Created)]
    [InlineData(129, HttpStatusCode.BadRequest)]
    public async Task Register_PasswordLengthBoundaries(int length, HttpStatusCode expected)
    {
        var response = await RegisterAsync(_factory.CreateClient(), NewEmail(), password: new string('p', length));

        response.StatusCode.Should().Be(expected);
    }

    [Theory]
    [InlineData(100, HttpStatusCode.Created)]
    [InlineData(101, HttpStatusCode.BadRequest)]
    public async Task Register_NameLengthBoundaries(int length, HttpStatusCode expected)
    {
        var response = await RegisterAsync(_factory.CreateClient(), NewEmail(), name: new string('n', length));

        response.StatusCode.Should().Be(expected);
    }

    [Fact]
    public async Task Register_TrimsEmail_AndLoginWorksWithDifferentCase()
    {
        var local = Guid.NewGuid().ToString("N");
        var response = await RegisterAsync(_factory.CreateClient(), $"  {local}@Contoh.Test ");
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        (await response.ReadJsonAsync()).GetProperty("user").GetProperty("email").GetString().Should().Be($"{local}@Contoh.Test");
        (await _factory.CreateClient().LoginAsync($"{local.ToUpperInvariant()}@CONTOH.TEST", Password)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Register_NewAccountsAreIsolated()
    {
        var (a, _) = await RegisteredClientAsync();
        var (b, _) = await RegisteredClientAsync();

        var pa = await (await a.GetAsync("/api/platforms")).ReadJsonAsync();
        var pb = await (await b.GetAsync("/api/platforms")).ReadJsonAsync();

        pa.GetArrayLength().Should().Be(5);
        pb.GetArrayLength().Should().Be(5);
        pa.EnumerateArray().Select(p => p.GetProperty("id").GetGuid())
            .Intersect(pb.EnumerateArray().Select(p => p.GetProperty("id").GetGuid())).Should().BeEmpty();
        var catsA = await (await a.GetAsync("/api/daily/categories")).ReadJsonAsync();
        catsA.GetArrayLength().Should().Be(8);
    }

    [Fact]
    public async Task Register_ExhaustingRegisterLimiter_DoesNotAffectLogin_AndLoginStillLocks()
    {
        var (_, email) = await RegisteredClientAsync();
        var ip = ApiFactory.NextIp();
        var client = _factory.CreateClient(ip);
        for (var i = 0; i < 5; i++)
        {
            await RegisterAsync(client, NewEmail(), password: "pendek");
        }
        await (await RegisterAsync(client, NewEmail())).AssertProblemAsync(HttpStatusCode.TooManyRequests, "REGISTER_RATE_LIMITED");

        (await _factory.CreateClient(ip).LoginAsync(email, Password)).StatusCode.Should().Be(HttpStatusCode.OK);
        var bad = await _factory.CreateClient(ip).LoginAsync(email, "salah-salah-salah");
        bad.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Register_WhileLoggedIn_ReplacesSessionWithNewAccount()
    {
        var (client, _) = await RegisteredClientAsync();
        var email2 = NewEmail();

        var response = await client.SendAsync(HttpMethod.Post, "/api/auth/register", new { email = email2, password = Password, website = "" }, withCookie: true);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        client.Token = TestClient.CookieValue(response);
        (await (await client.GetAsync("/api/auth/me")).ReadJsonAsync()).GetProperty("user").GetProperty("email").GetString().Should().Be(email2);
    }

    [Fact]
    public async Task Register_MissingBody_Returns400_NotServerError()
    {
        var response = await _factory.CreateClient().SendAsync(HttpMethod.Post, "/api/auth/register", new { }, withCookie: false);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Register_LocalPartOver64_Returns400WithEmailError_Never500()
    {
        var response = await RegisterAsync(_factory.CreateClient(), new string('a', 65) + "@contoh.test", name: null);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("email", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Register_LocalPart64_BlankName_Returns201()
    {
        var response = await RegisterAsync(_factory.CreateClient(), new string('a', 64) + "@contoh.test", name: null);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Register_TrailingSlashPath_IsStillRateLimited()
    {
        var client = _factory.CreateClient(ApiFactory.NextIp());

        for (var i = 0; i < 5; i++)
        {
            (await client.SendAsync(HttpMethod.Post, "/api/auth/register/", new { email = NewEmail(), password = "pendek" }, withCookie: false))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        var limited = await client.SendAsync(HttpMethod.Post, "/api/auth/register/", new { email = NewEmail(), password = Password }, withCookie: false);
        await limited.AssertProblemAsync(HttpStatusCode.TooManyRequests, "REGISTER_RATE_LIMITED");
    }

    [Fact]
    public async Task Register_RateLimit_SharedAcrossSameIpv6Prefix()
    {
        var prefix = $"2001:db8:{Random.Shared.Next(1, 0xffff):x}:{Random.Shared.Next(1, 0xffff):x}";
        for (var i = 0; i < 5; i++)
        {
            (await RegisterAsync(_factory.CreateClient($"{prefix}::{i + 1:x}"), NewEmail(), password: "pendek"))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        var limited = await RegisterAsync(_factory.CreateClient($"{prefix}:0:0:0:ffff"), NewEmail());

        await limited.AssertProblemAsync(HttpStatusCode.TooManyRequests, "REGISTER_RATE_LIMITED");
    }
}
