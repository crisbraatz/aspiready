using System.Net;

using Aspiready.Core.Infrastructure.Hosting;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Aspiready.Tests.Api.Infrastructure;

[Trait("Category", "Integration")]
public sealed class ApiReadinessTests : IAsyncLifetime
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
    public async Task PostgresRabbitMqAndValkeyChecksAreHealthyWhileTheBackingServicesRun()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);

        HealthReport report = await api.Services.GetRequiredService<HealthCheckService>()
            .CheckHealthAsync(registration => registration.Tags.Contains(ReadinessHostingExtensions.ReadyTag), TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        Assert.Equal(HealthStatus.Healthy, report.Status);
        Assert.Equal(["postgres", "rabbitmq", "valkey"], report.Entries.Keys.Order(StringComparer.Ordinal), StringComparer.Ordinal);
    }

    [Fact]
    public async Task ReadyEndpointAnswersOk()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);

        using HttpResponseMessage response = await session.GetAsync("/health/ready").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ReadyEndpointAnswers503WhenValkeyIsUnreachable()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["ConnectionStrings:valkey"] = "127.0.0.1:1" });
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api);

            using HttpResponseMessage response = await session.GetAsync("/health/ready").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }
    }
}