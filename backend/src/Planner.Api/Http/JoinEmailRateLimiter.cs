using System.Threading.RateLimiting;
using Planner.Application.Abstractions;
using Planner.Domain.Common;

namespace Planner.Api.Http;

// Caps how fast one owner can add invited emails, so the list cannot be used to spam other accounts.
public sealed class JoinEmailRateLimiter : IDisposable
{
    public const string ConfigKey = "JoinPlan:EmailAddLimit";
    private const int DefaultLimit = 30;
    private static readonly TimeSpan Window = TimeSpan.FromHours(1);

    private readonly PartitionedRateLimiter<Guid> _perUser;

    public JoinEmailRateLimiter(IConfiguration configuration)
    {
        var limit = configuration.GetValue(ConfigKey, DefaultLimit);
        _perUser = PartitionedRateLimiter.Create<Guid, Guid>(key =>
            RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limit,
                Window = Window,
                QueueLimit = 0,
                AutoReplenishment = true,
            }));
    }

    public int? TryAcquire(Guid userId)
    {
        using var lease = _perUser.AttemptAcquire(userId);
        if (lease.IsAcquired)
        {
            return null;
        }

        return lease.TryGetMetadata(MetadataName.RetryAfter, out var delay) ? Math.Max(1, (int)Math.Ceiling(delay.TotalSeconds)) : 1;
    }

    public void Dispose() => _perUser.Dispose();
}

public sealed class JoinEmailRateLimitFilter(JoinEmailRateLimiter limiter) : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var userId = context.HttpContext.RequestServices.GetRequiredService<ICurrentUser>().UserId;
        if (limiter.TryAcquire(userId) is { } retryAfter)
        {
            throw new DomainException(
                ErrorCodes.JoinPlanRateLimited,
                "Terlalu banyak email undangan ditambahkan. Coba lagi nanti.",
                new Dictionary<string, object?> { [ProblemWriter.RetryAfterKey] = retryAfter });
        }

        return next(context);
    }
}
