using System.Threading.RateLimiting;
using Planner.Application.Abstractions;
using Planner.Domain.Common;

namespace Planner.Api.Http;

public sealed class JoinCodeRateLimiter : IDisposable
{
    public const string ConfigKey = "JoinPlan:CodeAttemptLimit";
    public const string NetworkConfigKey = "JoinPlan:CodeNetworkLimit";
    public const string InvalidConfigKey = "JoinPlan:InvalidCodeLimit";
    private const int DefaultLimit = 10;
    private const int DefaultNetworkLimit = 30;
    private const int DefaultInvalidLimit = 30;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan BreakerWindow = TimeSpan.FromMinutes(1);

    private readonly PartitionedRateLimiter<string> _perUser;
    private readonly PartitionedRateLimiter<string> _perIp;
    private readonly PartitionedRateLimiter<string> _perNetwork;
    private readonly IAppClock _clock;
    private readonly ILogger<JoinCodeRateLimiter> _logger;
    private readonly int _invalidLimit;
    private readonly Lock _breakerGate = new();
    private DateTimeOffset _breakerWindowEnd = DateTimeOffset.MinValue;
    private int _invalidCount;
    private int _inFlight;
    private bool _tripped;

    public JoinCodeRateLimiter(IConfiguration configuration, IAppClock clock, ILogger<JoinCodeRateLimiter> logger)
    {
        var limit = configuration.GetValue(ConfigKey, DefaultLimit);
        _perUser = Create(limit);
        _perIp = Create(limit);
        _perNetwork = Create(configuration.GetValue(NetworkConfigKey, DefaultNetworkLimit));
        _invalidLimit = configuration.GetValue(InvalidConfigKey, DefaultInvalidLimit);
        _clock = clock;
        _logger = logger;
    }

    // Reserves a slot atomically: every request in flight is counted as a possible invalid code, so a burst cannot overshoot the limit.
    // Returns the seconds to wait when the breaker is open, otherwise null (the caller must then call Exit).
    public int? TryEnter()
    {
        lock (_breakerGate)
        {
            ExpireBreaker();
            if (_invalidCount + _inFlight >= _invalidLimit)
            {
                return _invalidCount > 0 ? Math.Max(1, (int)Math.Ceiling((_breakerWindowEnd - _clock.Now).TotalSeconds)) : 1;
            }

            _inFlight++;
            return null;
        }
    }

    public void Exit()
    {
        lock (_breakerGate)
        {
            _inFlight--;
        }
    }

    public void RecordInvalid()
    {
        lock (_breakerGate)
        {
            ExpireBreaker();
            if (_invalidCount == 0)
            {
                _breakerWindowEnd = _clock.Now + BreakerWindow;
            }

            _invalidCount++;
            if (_invalidCount >= _invalidLimit && !_tripped)
            {
                _tripped = true;
                _logger.LogWarning(
                    "Invite code breaker tripped: {Limit} invalid codes reached within {Seconds} seconds",
                    _invalidLimit,
                    (int)BreakerWindow.TotalSeconds);
            }
        }
    }

    // Each partition consumes one permit per request; a rejection by an earlier partition leaves the later ones untouched.
    public int? TryAcquire(Guid userId, string ipKey, string? networkKey)
    {
        using var user = _perUser.AttemptAcquire(userId.ToString("N"));
        if (!user.IsAcquired)
        {
            return RetryAfter(user);
        }

        using var ip = _perIp.AttemptAcquire(ipKey);
        if (!ip.IsAcquired)
        {
            return RetryAfter(ip);
        }

        if (networkKey is null)
        {
            return null;
        }

        using var network = _perNetwork.AttemptAcquire(networkKey);
        return network.IsAcquired ? null : RetryAfter(network);
    }

    public void Dispose()
    {
        _perUser.Dispose();
        _perIp.Dispose();
        _perNetwork.Dispose();
    }

    private void ExpireBreaker()
    {
        if (_invalidCount > 0 && _clock.Now >= _breakerWindowEnd)
        {
            _invalidCount = 0;
            _tripped = false;
        }
    }

    private static int RetryAfter(RateLimitLease lease) =>
        lease.TryGetMetadata(MetadataName.RetryAfter, out var delay) ? Math.Max(1, (int)Math.Ceiling(delay.TotalSeconds)) : 1;

    private static PartitionedRateLimiter<string> Create(int limit) =>
        PartitionedRateLimiter.Create<string, string>(key =>
            RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limit,
                Window = Window,
                QueueLimit = 0,
                AutoReplenishment = true,
            }));
}

public sealed class JoinCodeRateLimitFilter(JoinCodeRateLimiter limiter, ClientIpResolver ipResolver) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (limiter.TryEnter() is { } open)
        {
            throw RateLimited(open);
        }

        try
        {
            var userId = http.RequestServices.GetRequiredService<ICurrentUser>().UserId;
            var ip = ipResolver.Resolve(http);
            if (limiter.TryAcquire(userId, ClientIpResolver.RateLimitKey(ip), ClientIpResolver.NetworkRateLimitKey(ip)) is { } retryAfter)
            {
                throw RateLimited(retryAfter);
            }

            return await next(context);
        }
        catch (DomainException e) when (e.Code == ErrorCodes.JoinPlanInviteInvalid)
        {
            limiter.RecordInvalid();
            throw;
        }
        finally
        {
            limiter.Exit();
        }
    }

    private static DomainException RateLimited(int retryAfter) => new(
        ErrorCodes.JoinPlanRateLimited,
        "Terlalu banyak percobaan kode undangan. Coba lagi dalam beberapa menit.",
        new Dictionary<string, object?> { [ProblemWriter.RetryAfterKey] = retryAfter });
}

public static class RequestLogPath
{
    private const string GabungPrefix = "/api/gabung/";

    // Invite codes are bearer secrets for joining a plan; they must never reach the request log.
    public static string Mask(string? path) =>
        path is not null && path.StartsWith(GabungPrefix, StringComparison.OrdinalIgnoreCase) ? GabungPrefix + "***" : path ?? "";
}

// Hosting scopes put the raw request path on the LogContext; rewrite it so no event carries an invite code.
public sealed class MaskRequestPathEnricher : Serilog.Core.ILogEventEnricher
{
    private static readonly string[] Names = ["RequestPath", "Path"];

    public void Enrich(Serilog.Events.LogEvent logEvent, Serilog.Core.ILogEventPropertyFactory propertyFactory)
    {
        foreach (var name in Names)
        {
            if (logEvent.Properties.TryGetValue(name, out var value) && value is Serilog.Events.ScalarValue { Value: string path })
            {
                logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty(name, RequestLogPath.Mask(path)));
            }
        }
    }
}
