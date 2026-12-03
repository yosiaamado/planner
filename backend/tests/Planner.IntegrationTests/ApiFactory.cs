using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Planner.Application.Abstractions;
using Planner.Application.Auth;
using Planner.Domain.Entities;
using Planner.Infrastructure.Persistence;

namespace Planner.IntegrationTests;

public sealed class ApiFactory(
    string connectionString,
    int joinCodeAttemptLimit = 1000,
    int joinCodeNetworkLimit = 100_000,
    int invalidCodeLimit = 100_000,
    string logLevel = "Fatal",
    int joinEmailAddLimit = 100_000)
    : WebApplicationFactory<Program>
{
    public const string Origin = "https://planner.test";
    public const string DefaultPassword = "correct-horse-battery";
    public const string ChromeWindows =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";

    private static int _ipCounter;

    public TestClock Clock { get; } = new();

    public CapturingLogSink Logs { get; } = new();

    public string ConnectionString { get; } = connectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = ConnectionString,
            ["App:PublicOrigin"] = Origin,
            ["Startup:RunMigrations"] = "false",
            ["Auth:CookieSecure"] = "true",
            ["Serilog:MinimumLevel:Default"] = logLevel,
            ["JoinPlan:CodeAttemptLimit"] = joinCodeAttemptLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["JoinPlan:CodeNetworkLimit"] = joinCodeNetworkLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["JoinPlan:EmailAddLimit"] = joinEmailAddLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["JoinPlan:InvalidCodeLimit"] = invalidCodeLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(settings));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAppClock>();
            services.AddSingleton<IAppClock>(Clock);
            services.AddSingleton<Microsoft.AspNetCore.Hosting.IStartupFilter, LoopbackPeerStartupFilter>();
            services.AddSingleton<Planner.Api.Endpoints.IEndpointModule, ProvisioningProbeModule>();
            services.AddSingleton<Planner.Api.Endpoints.IEndpointModule, GabungBoomModule>();
            services.AddSingleton<Serilog.Core.ILogEventSink>(Logs);
        });
    }

    // Every test gets its own X-Real-IP so the per-IP login throttle never leaks between tests.
    public TestClient CreateClient(string? ip = null, string? userAgent = ChromeWindows)
    {
        var http = CreateRawClient();
        http.DefaultRequestHeaders.Add("Origin", Origin);
        http.DefaultRequestHeaders.Add("X-Real-IP", ip ?? NextIp());
        if (userAgent is not null)
        {
            http.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
        }

        return new TestClient(http);
    }

    public HttpClient CreateRawClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false, AllowAutoRedirect = false });

    public static string NextIp()
    {
        var n = Interlocked.Increment(ref _ipCounter);
        return $"198.51.{(n / 250) + 1}.{(n % 250) + 1}";
    }

    public async Task<(Guid Id, string Email)> CreateUserAsync(string? email = null, string password = DefaultPassword, string name = "Pemilik Contoh")
    {
        email ??= $"{Guid.NewGuid():N}@planner.test";
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = new User
        {
            Email = email,
            EmailNormalized = email.Trim().ToLowerInvariant(),
            Name = name,
            PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash(password),
            CreatedAt = Clock.Now,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return (user.Id, email);
    }

    public async Task<TestClient> LoggedInClientAsync(string? email = null, string password = DefaultPassword, string? ip = null)
    {
        var (_, createdEmail) = await CreateUserAsync(email, password);
        var client = CreateClient(ip);
        var response = await client.LoginAsync(createdEmail, password);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return client;
    }

    public async Task<List<Dictionary<string, object?>>> QueryAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        var rows = new List<Dictionary<string, object?>>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var row = new Dictionary<string, object?>();
            for (var i = 0; i < reader.FieldCount; i++)
            {
                row[reader.GetName(i)] = await reader.IsDBNullAsync(i) ? null : reader.GetValue(i);
            }

            rows.Add(row);
        }

        return rows;
    }

    private sealed class LoopbackPeerStartupFilter : Microsoft.AspNetCore.Hosting.IStartupFilter
    {
        public Action<Microsoft.AspNetCore.Builder.IApplicationBuilder> Configure(Action<Microsoft.AspNetCore.Builder.IApplicationBuilder> next) =>
            app =>
            {
                app.Use(async (context, nextMiddleware) =>
                {
                    context.Connection.RemoteIpAddress ??= IPAddress.Loopback;
                    await nextMiddleware();
                });
                next(app);
            };
    }
}

public sealed class TestClient(HttpClient http)
{
    public const string CookieName = "dp_session";

    public HttpClient Http { get; } = http;

    public string? Token { get; set; }

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null, bool withCookie = true)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (withCookie && Token is not null)
        {
            request.Headers.Add("Cookie", $"{CookieName}={Token}");
        }

        return await Http.SendAsync(request);
    }

    public Task<HttpResponseMessage> GetAsync(string path) => SendAsync(HttpMethod.Get, path);

    public Task<HttpResponseMessage> PostAsync(string path, object? body = null) => SendAsync(HttpMethod.Post, path, body);

    public Task<HttpResponseMessage> PutAsync(string path, object? body) => SendAsync(HttpMethod.Put, path, body);

    public Task<HttpResponseMessage> DeleteAsync(string path) => SendAsync(HttpMethod.Delete, path);

    public async Task<HttpResponseMessage> LoginAsync(string email, string password)
    {
        var response = await SendAsync(HttpMethod.Post, "/api/auth/login", new { email, password }, withCookie: false);
        if (response.IsSuccessStatusCode)
        {
            Token = CookieValue(response)!;
        }

        return response;
    }

    public static IReadOnlyList<string> SetCookies(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.Where(v => v.StartsWith($"{CookieName}=", StringComparison.Ordinal)).ToList()
            : [];

    public static string? CookieValue(HttpResponseMessage response) =>
        SetCookies(response).Select(c => c[(CookieName.Length + 1)..].Split(';')[0]).FirstOrDefault(v => v.Length > 0);
}

public static class ResponseExtensions
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<HttpResponseMessage, JsonDocument> Cache = new();

    // The test server hands out a one-shot stream, so the parsed body is cached for repeated reads.
    public static async Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response)
    {
        if (!Cache.TryGetValue(response, out var document))
        {
            document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Cache.Add(response, document);
        }

        return document.RootElement;
    }

    public static async Task AssertProblemAsync(this HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.Should().Be(status);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        var body = await response.ReadJsonAsync();
        body.GetProperty("code").GetString().Should().Be(code);
        body.GetProperty("status").GetInt32().Should().Be((int)status);
        body.TryGetProperty("traceId", out _).Should().BeTrue();
    }
}

public sealed class ApiFixture : IAsyncLifetime
{
    public ApiFactory Factory { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        Factory = new ApiFactory(await PostgresFixture.CreateDatabaseAsync());
    }

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
    }
}

public sealed class CapturingLogSink : Serilog.Core.ILogEventSink
{
    public System.Collections.Concurrent.ConcurrentQueue<Serilog.Events.LogEvent> Events { get; } = new();

    public void Emit(Serilog.Events.LogEvent logEvent) => Events.Enqueue(logEvent);
}

public sealed class GabungBoomModule : Planner.Api.Endpoints.IEndpointModule
{
    public void MapEndpoints(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder app) =>
        app.MapGet("/api/gabung/{kode}/boom", (string kode) => Task.FromException<IResult>(new InvalidOperationException("boom")));
}
