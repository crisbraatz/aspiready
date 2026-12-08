using System.Text.Json;

using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Aspiready.Core.Infrastructure.Health;

public static class FileHealthProbe
{
    public static async Task<bool> IsHealthyAsync(HealthProbeOptions options, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (!File.Exists(options.StatusFilePath))
        {
            return false;
        }

        try
        {
            using FileStream stream = File.OpenRead(options.StatusFilePath);
            FileHealthStatus? status = await JsonSerializer.DeserializeAsync<FileHealthStatus>(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

            return status is not null
                && (string.Equals(status.Status, nameof(HealthStatus.Healthy), StringComparison.Ordinal) || string.Equals(status.Status, nameof(HealthStatus.Degraded), StringComparison.Ordinal))
                && timeProvider.GetUtcNow() - status.TimestampUtc <= options.MaxAge;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
    }
}