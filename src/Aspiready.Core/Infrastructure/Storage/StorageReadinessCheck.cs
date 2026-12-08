using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Aspiready.Core.Infrastructure.Storage;

public sealed class StorageReadinessCheck(ObjectStorage storage) : IHealthCheck
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);

        bool reachable = await storage.CanReachBucketAsync(timeout.Token).ConfigureAwait(false);

        return reachable ? HealthCheckResult.Healthy() : HealthCheckResult.Degraded("Object storage is unreachable.");
    }
}