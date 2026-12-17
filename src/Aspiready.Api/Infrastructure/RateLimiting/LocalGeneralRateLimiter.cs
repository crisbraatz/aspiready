using System.Threading.RateLimiting;

namespace Aspiready.Api.Infrastructure.RateLimiting;

internal sealed class LocalGeneralRateLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<LocalRateLimitRequest> _limiter = PartitionedRateLimiter.Create<LocalRateLimitRequest, string>(request =>
        RateLimitPartition.GetFixedWindowLimiter(
            request.Key,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = request.Options.PermitLimit,
                Window = request.Options.Window,
                QueueLimit = 0,
                AutoReplenishment = true,
            }));

    public RateLimitDecision Acquire(string policy, string partition, RateLimitPolicyOptions options)
    {
        ArgumentException.ThrowIfNullOrEmpty(policy);
        ArgumentNullException.ThrowIfNull(partition);
        ArgumentNullException.ThrowIfNull(options);

        using RateLimitLease lease = _limiter.AttemptAcquire(new LocalRateLimitRequest($"{policy}:{partition}", options));

        if (lease.IsAcquired)
        {
            return new RateLimitDecision(Allowed: true, RetryAfterSeconds: 0);
        }

        int windowSeconds = (int)Math.Ceiling(options.Window.TotalSeconds);
        int retryAfterSeconds = lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter) ? (int)Math.Ceiling(retryAfter.TotalSeconds) : windowSeconds;

        return new RateLimitDecision(Allowed: false, RetryAfterSeconds: Math.Clamp(retryAfterSeconds, 1, windowSeconds));
    }

    public void Dispose()
    {
        _limiter.Dispose();
    }
}