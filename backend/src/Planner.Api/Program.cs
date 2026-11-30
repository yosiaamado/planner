using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Planner.Api.Endpoints;
using Planner.Api.Http;
using Planner.Api.Json;
using Planner.Application;
using Planner.Application.Abstractions;
using Planner.Application.Auth;
using Planner.Domain.Common;
using Planner.Infrastructure;
using Planner.Infrastructure.Persistence;
using Planner.Infrastructure.Seeding;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

if (args.FirstOrDefault() == "seed")
{
    return await SeedCli.RunAsync(args);
}

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, logger) =>
    logger.ReadFrom.Configuration(context.Configuration).ReadFrom.Services(services).Enrich.FromLogContext()
        .WriteTo.Console(new RenderedCompactJsonFormatter()));

builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddSingleton<SessionCookie>();
builder.Services.AddSingleton<ClientIpResolver>();
builder.Services.AddOptions<SessionPolicyOptions>().Bind(builder.Configuration.GetSection(SessionPolicyOptions.Section));

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower));
    options.SerializerOptions.Converters.Add(new YearMonthJsonConverter());
    options.SerializerOptions.Converters.Add(new DateOnlyConverter());
});
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ExceptionToProblemDetailsHandler>();

builder.Services.AddAuthentication(SessionAuthenticationHandler.SchemeName)
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, SessionAuthenticationHandler>(SessionAuthenticationHandler.SchemeName, null);
builder.Services.AddAuthorization(options =>
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// Each login hashes with ~19 MiB of argon2 memory, so concurrency is capped instead of queued.
builder.Services.AddRateLimiter(options =>
{
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        context.Request.Path.Equals("/api/auth/login", StringComparison.OrdinalIgnoreCase)
            ? RateLimitPartition.GetConcurrencyLimiter("login", _ => new ConcurrencyLimiterOptions { PermitLimit = 4, QueueLimit = 0 })
            : RateLimitPartition.GetNoLimiter("open"));
    options.OnRejected = (rejected, _) => new ValueTask(ProblemWriter.WriteAsync(
        rejected.HttpContext,
        ErrorCodes.LoginLocked,
        "Terlalu banyak percobaan login. Coba lagi sebentar lagi.",
        new Dictionary<string, object?> { [ProblemWriter.RetryAfterKey] = 1 }));
});

builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>();

foreach (var type in Assembly.GetExecutingAssembly().GetTypes()
             .Where(t => t is { IsAbstract: false, IsInterface: false } && typeof(IEndpointModule).IsAssignableFrom(t)))
{
    builder.Services.AddSingleton(typeof(IEndpointModule), type);
}

var app = builder.Build();

app.UseSerilogRequestLogging(options =>
    options.GetLevel = (http, _, ex) =>
        ex is not null || http.Response.StatusCode >= 500 ? LogEventLevel.Error
        : http.Response.StatusCode >= 400 ? LogEventLevel.Warning
        : LogEventLevel.Information);
app.UseExceptionHandler();
app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        return Task.CompletedTask;
    });
    await next(context);
});
app.UseMiddleware<OriginCheckMiddleware>();

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous();
foreach (var module in app.Services.GetServices<IEndpointModule>())
{
    module.MapEndpoints(app);
}

await DbInitializer.RunAsync(app.Services);
await app.RunAsync();
return 0;

public partial class Program;
