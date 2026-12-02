using Microsoft.Extensions.Diagnostics.HealthChecks;

using StackExchange.Redis;

namespace Aspiready.Api.Infrastructure;

internal sealed class ValkeyReadinessCheck(IConnectionMultiplexer valkey) : IHealthCheck
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        try
        {
            _ = await valkey.GetDatabase().PingAsync().WaitAsync(Timeout, cancellationToken).ConfigureAwait(false);

            return HealthCheckResult.Healthy();
        }
        catch (Exception exception) when (exception is RedisException or TimeoutException)
        {
            return HealthCheckResult.Unhealthy("Valkey is unreachable.");
        }
    }
}