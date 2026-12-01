using System.Text.Json;

using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Aspiready.Core.Infrastructure.Health;

internal sealed class FileHealthCheckPublisher(IOptions<HealthProbeOptions> options, TimeProvider timeProvider) : IHealthCheckPublisher
{
    public async Task PublishAsync(HealthReport report, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);

        string path = options.Value.StatusFilePath;
        string temporaryPath = $"{path}.tmp";
        FileHealthStatus status = new(report.Status.ToString(), timeProvider.GetUtcNow());

        string? directory = Path.GetDirectoryName(path);

        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using (FileStream stream = File.Create(temporaryPath))
        {
            await JsonSerializer.SerializeAsync(stream, status, cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        File.Move(temporaryPath, path, overwrite: true);
    }
}