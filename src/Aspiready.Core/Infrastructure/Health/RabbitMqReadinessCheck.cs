using Microsoft.Extensions.Diagnostics.HealthChecks;

using Wolverine.RabbitMQ.Internal;
using Wolverine.Runtime;
using Wolverine.Transports;

namespace Aspiready.Core.Infrastructure.Health;

public sealed class RabbitMqReadinessCheck(IWolverineRuntime runtime) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        RabbitMqTransport transport = runtime.Options.Transports.GetOrCreate<RabbitMqTransport>();

        TransportHealthResult result = await transport.BuildHealthCheck(runtime).CheckHealthAsync(cancellationToken).ConfigureAwait(false);

        return result.Status == TransportHealthStatus.Healthy
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("RabbitMQ is unreachable.");
    }
}