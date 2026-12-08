using Aspiready.Core.Infrastructure.Hosting;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace Aspiready.Tests.Infrastructure.Health;

[Trait("Category", "Integration")]
public sealed class WorkerReadinessTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task PostgresRabbitMqAndStorageChecksAreHealthyWhileTheBackingServicesRun()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        HealthReport report = await worker.Services.GetRequiredService<HealthCheckService>()
            .CheckHealthAsync(registration => registration.Tags.Contains(ReadinessHostingExtensions.ReadyTag), TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        Assert.Equal(HealthStatus.Healthy, report.Status);
        Assert.Equal(["postgres", "rabbitmq", "storage"], report.Entries.Keys.Order(StringComparer.Ordinal), StringComparer.Ordinal);
    }
}