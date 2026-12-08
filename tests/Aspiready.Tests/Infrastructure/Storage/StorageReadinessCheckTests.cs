using Aspiready.Core.Infrastructure.Storage;

using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Aspiready.Tests.Infrastructure.Storage;

[Trait("Category", "Integration")]
public sealed class StorageReadinessCheckTests
{
    [Fact]
    public async Task ReportsHealthyWhenTheBucketIsReachable()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        StorageReadinessCheck check = new(StorageTestSupport.Create(fixture));

        HealthCheckResult result = await check.CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    [Fact]
    public async Task ReportsDegradedWhenStorageIsUnreachable()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        StorageReadinessCheck check = new(StorageTestSupport.Create(fixture, "http://127.0.0.1:1"));

        HealthCheckResult result = await check.CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Equal(HealthStatus.Degraded, result.Status);
    }

    [Fact]
    public async Task ReportsDegradedWhenTheBucketDoesNotExist()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        StorageReadinessCheck check = new(StorageTestSupport.Create(fixture, bucket: "absent-" + Guid.NewGuid().ToString("N")));

        HealthCheckResult result = await check.CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Equal(HealthStatus.Degraded, result.Status);
    }
}