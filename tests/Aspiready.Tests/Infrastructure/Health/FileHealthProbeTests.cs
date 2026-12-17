using System.Text.Json;

using Aspiready.Core.Infrastructure.Health;

using Microsoft.Extensions.Time.Testing;

namespace Aspiready.Tests.Infrastructure.Health;

[Trait("Category", "Unit")]
public sealed class FileHealthProbeTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"aspiready-probe-{Guid.NewGuid():N}.json");

    private readonly FakeTimeProvider _time = new(IntegrationFixture.StartInstant);

    public void Dispose()
    {
        File.Delete(_path);
    }

    [Theory]
    [InlineData("Healthy", true)]
    [InlineData("Degraded", true)]
    [InlineData("Unhealthy", false)]
    public async Task StatusDecidesTheProbe(string status, bool expected)
    {
        await WriteAsync(status, _time.GetUtcNow()).ConfigureAwait(true);

        bool healthy = await FileHealthProbe.IsHealthyAsync(new HealthProbeOptions { StatusFilePath = _path }, _time, TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Equal(expected, healthy);
    }

    [Fact]
    public async Task AStaleDegradedStatusIsNotHealthy()
    {
        await WriteAsync("Degraded", _time.GetUtcNow().AddMinutes(-5)).ConfigureAwait(true);

        bool healthy = await FileHealthProbe.IsHealthyAsync(new HealthProbeOptions { StatusFilePath = _path }, _time, TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.False(healthy);
    }

    private async Task WriteAsync(string status, DateTimeOffset timestamp)
    {
        await File.WriteAllTextAsync(_path, JsonSerializer.Serialize(new { Status = status, TimestampUtc = timestamp }), TestContext.Current.CancellationToken).ConfigureAwait(false);
    }
}