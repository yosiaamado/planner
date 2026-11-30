using System.Net;
using System.Net.Http.Json;

namespace Planner.IntegrationTests;

public sealed class CsrfTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public CsrfTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private async Task<HttpResponseMessage> PostLoginAsync(string email, string? origin, string? referer = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email, password = ApiFactory.DefaultPassword }),
        };
        request.Headers.Add("X-Real-IP", ApiFactory.NextIp());
        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        if (referer is not null)
        {
            request.Headers.Add("Referer", referer);
        }

        return await _factory.CreateRawClient().SendAsync(request);
    }

    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("http://planner.test")]
    [InlineData("https://planner.test:8443")]
    [InlineData("null")]
    public async Task Mutation_ForeignOrigin_403(string origin)
    {
        var (_, email) = await _factory.CreateUserAsync();

        var response = await PostLoginAsync(email, origin);

        await response.AssertProblemAsync(HttpStatusCode.Forbidden, "CSRF_REJECTED");
        TestClient.SetCookies(response).Should().BeEmpty();
    }

    [Fact]
    public async Task Mutation_MissingOriginAndReferer_403()
    {
        var (_, email) = await _factory.CreateUserAsync();

        var response = await PostLoginAsync(email, origin: null);

        await response.AssertProblemAsync(HttpStatusCode.Forbidden, "CSRF_REJECTED");
    }

    [Fact]
    public async Task Mutation_ForeignRefererWithoutOrigin_403()
    {
        var (_, email) = await _factory.CreateUserAsync();

        var response = await PostLoginAsync(email, origin: null, referer: "https://evil.example/planner.test");

        await response.AssertProblemAsync(HttpStatusCode.Forbidden, "CSRF_REJECTED");
    }

    [Fact]
    public async Task Mutation_ForeignOriginWinsOverMatchingReferer_403()
    {
        var (_, email) = await _factory.CreateUserAsync();

        var response = await PostLoginAsync(email, origin: "https://evil.example", referer: $"{ApiFactory.Origin}/login");

        await response.AssertProblemAsync(HttpStatusCode.Forbidden, "CSRF_REJECTED");
    }

    [Fact]
    public async Task Mutation_SameOrigin_Ok_IncludingLogin()
    {
        var (_, email) = await _factory.CreateUserAsync();

        (await PostLoginAsync(email, ApiFactory.Origin)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await PostLoginAsync(email, ApiFactory.Origin.ToUpperInvariant())).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Mutation_RefererFallback_Ok()
    {
        var (_, email) = await _factory.CreateUserAsync();

        var response = await PostLoginAsync(email, origin: null, referer: $"{ApiFactory.Origin}/login?next=/");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AuthenticatedMutation_ForeignOrigin_403_AndSessionSurvives()
    {
        var client = await _factory.LoggedInClientAsync();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        request.Headers.Add("Cookie", $"{TestClient.CookieName}={client.Token}");
        request.Headers.Add("Origin", "https://evil.example");

        var response = await _factory.CreateRawClient().SendAsync(request);

        await response.AssertProblemAsync(HttpStatusCode.Forbidden, "CSRF_REJECTED");
        (await client.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Get_WithoutOrigin_Ok()
    {
        var client = await _factory.LoggedInClientAsync();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Add("Cookie", $"{TestClient.CookieName}={client.Token}");

        var response = await _factory.CreateRawClient().SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
