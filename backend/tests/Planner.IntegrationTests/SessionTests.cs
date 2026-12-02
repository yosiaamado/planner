using System.Net;

namespace Planner.IntegrationTests;

public sealed class SessionTests : IClassFixture<ApiFixture>
{
    private const string AndroidChrome =
        "Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Mobile Safari/537.36";

    private readonly ApiFactory _factory;

    public SessionTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private async Task<(TestClient A, TestClient B, string Email)> TwoDevicesAsync()
    {
        var (_, email) = await _factory.CreateUserAsync();
        var a = _factory.CreateClient();
        var b = _factory.CreateClient(userAgent: AndroidChrome);
        (await a.LoginAsync(email, ApiFactory.DefaultPassword)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await b.LoginAsync(email, ApiFactory.DefaultPassword)).StatusCode.Should().Be(HttpStatusCode.OK);
        return (a, b, email);
    }

    [Fact]
    public async Task List_ActiveOnly_CurrentMarked_LabelsDevices()
    {
        var (a, b, _) = await TwoDevicesAsync();
        _factory.Clock.Advance(TimeSpan.FromMinutes(10));
        (await a.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
        _factory.Clock.Advance(TimeSpan.FromMinutes(1));
        (await b.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);

        var list = await (await a.GetAsync("/api/sessions")).ReadJsonAsync();

        var items = list.EnumerateArray().ToList();
        items.Should().HaveCount(2);
        items[0].GetProperty("deviceLabel").GetString().Should().Be("Chrome · Android");
        items[0].GetProperty("current").GetBoolean().Should().BeFalse();
        items[1].GetProperty("deviceLabel").GetString().Should().Be("Chrome · Windows");
        items[1].GetProperty("current").GetBoolean().Should().BeTrue();
        items[1].GetProperty("createdAt").GetString().Should().EndWith("+07:00");
        items[1].GetProperty("ipLast").GetString().Should().NotBeNullOrEmpty();

        (await b.PostAsync("/api/auth/logout")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await (await a.GetAsync("/api/sessions")).ReadJsonAsync()).GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task List_HidesSessionsIdleOver30Days()
    {
        var (a, b, _) = await TwoDevicesAsync();
        _factory.Clock.Advance(TimeSpan.FromDays(20));
        (await a.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
        _factory.Clock.Advance(TimeSpan.FromDays(11));

        var list = await (await a.GetAsync("/api/sessions")).ReadJsonAsync();

        list.GetArrayLength().Should().Be(1);
        list[0].GetProperty("current").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Logout_RevokesOnlyCurrent()
    {
        var (a, b, _) = await TwoDevicesAsync();

        var response = await a.PostAsync("/api/auth/logout");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        TestClient.SetCookies(response).Should().ContainSingle().Which.ToLowerInvariant().Should().Contain("max-age=0");
        (await a.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await b.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task LogoutAll_RevokesAll()
    {
        var (a, b, _) = await TwoDevicesAsync();

        var response = await a.PostAsync("/api/auth/logout-all");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        TestClient.SetCookies(response).Should().ContainSingle().Which.ToLowerInvariant().Should().Contain("max-age=0");
        (await a.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await b.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task LogoutAll_LeavesOtherUsersSessionsAlone()
    {
        var (a, _, _) = await TwoDevicesAsync();
        var other = await _factory.LoggedInClientAsync();

        await a.PostAsync("/api/auth/logout-all");

        (await other.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ChangePassword_RevokesOthersKeepsCurrent()
    {
        var (a, b, email) = await TwoDevicesAsync();

        var response = await a.PostAsync(
            "/api/auth/change-password",
            new { currentPassword = ApiFactory.DefaultPassword, newPassword = "a-brand-new-password" });

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await a.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await b.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var fresh = _factory.CreateClient();
        (await fresh.LoginAsync(email, ApiFactory.DefaultPassword)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await fresh.LoginAsync(email, "a-brand-new-password")).StatusCode.Should().Be(HttpStatusCode.OK);

        var row = (await _factory.QueryAsync("select password_changed_at from users where email_normalized = @e", ("e", email))).Single();
        row["password_changed_at"].Should().NotBeNull();
    }

    [Fact]
    public async Task ChangePassword_WrongCurrent_400AndNothingRevoked()
    {
        var (a, b, _) = await TwoDevicesAsync();

        var response = await a.PostAsync(
            "/api/auth/change-password", new { currentPassword = "not-the-password", newPassword = "a-brand-new-password" });

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "CURRENT_PASSWORD_WRONG");
        (await b.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ChangePassword_ShortOrSame_400FieldError()
    {
        var client = await _factory.LoggedInClientAsync();

        var tooShort = await client.PostAsync(
            "/api/auth/change-password", new { currentPassword = ApiFactory.DefaultPassword, newPassword = "short" });
        var same = await client.PostAsync(
            "/api/auth/change-password", new { currentPassword = ApiFactory.DefaultPassword, newPassword = ApiFactory.DefaultPassword });

        await tooShort.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await tooShort.ReadJsonAsync()).GetProperty("errors").TryGetProperty("newPassword", out _).Should().BeTrue();
        await same.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await same.ReadJsonAsync()).GetProperty("errors").TryGetProperty("newPassword", out _).Should().BeTrue();
    }

    [Fact]
    public async Task DeleteSession_OtherDevice_RevokesIt()
    {
        var (a, b, _) = await TwoDevicesAsync();
        var list = await (await a.GetAsync("/api/sessions")).ReadJsonAsync();
        var bId = list.EnumerateArray().Single(s => !s.GetProperty("current").GetBoolean()).GetProperty("id").GetGuid();

        var response = await a.DeleteAsync($"/api/sessions/{bId}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        TestClient.SetCookies(response).Should().BeEmpty();
        (await b.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await a.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await a.DeleteAsync($"/api/sessions/{bId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteSession_Current_ClearsCookie()
    {
        var client = await _factory.LoggedInClientAsync();
        var list = await (await client.GetAsync("/api/sessions")).ReadJsonAsync();
        var id = list[0].GetProperty("id").GetGuid();

        var response = await client.DeleteAsync($"/api/sessions/{id}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        TestClient.SetCookies(response).Should().ContainSingle().Which.ToLowerInvariant().Should().Contain("max-age=0");
        (await client.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task DeleteSession_OtherUser_404()
    {
        var victim = await _factory.LoggedInClientAsync();
        var attacker = await _factory.LoggedInClientAsync();
        var victimSession = (await (await victim.GetAsync("/api/sessions")).ReadJsonAsync())[0].GetProperty("id").GetGuid();

        var response = await attacker.DeleteAsync($"/api/sessions/{victimSession}");

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        (await victim.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
