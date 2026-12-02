using Microsoft.Extensions.Diagnostics.HealthChecks;

using Npgsql;

namespace Aspiready.Core.Infrastructure.Health;

public sealed class PostgresReadinessCheck(NpgsqlDataSource dataSource) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            NpgsqlCommand command = dataSource.CreateCommand("SELECT 1");
            await using (command.ConfigureAwait(false))
            {
                _ = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            }

            return HealthCheckResult.Healthy();
        }
        catch (NpgsqlException)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL is unreachable.");
        }
    }
}