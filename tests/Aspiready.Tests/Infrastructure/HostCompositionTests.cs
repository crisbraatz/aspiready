using System.Net;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Npgsql;

namespace Aspiready.Tests.Infrastructure;

[Trait("Category", "Integration")]
public sealed class HostCompositionTests : IAsyncLifetime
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
    public async Task WorkerHostUsesContainersAndFakeTime()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        NpgsqlDataSource dataSource = worker.Services.GetRequiredService<NpgsqlDataSource>();
        NpgsqlCommand command = dataSource.CreateCommand("SELECT current_database()");
        await using (command.ConfigureAwait(true))
        {
            object? database = await command.ExecuteScalarAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal("platform", database);
        }

        Assert.Same(fixture.Time, worker.Services.GetRequiredService<TimeProvider>());
        Assert.True(fixture.Time.GetUtcNow() >= IntegrationFixture.StartInstant);
    }

    [Fact]
    public async Task ApiHostRespondsWithFakeTime()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);

        using HttpClient client = api.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(new Uri("/health/live", UriKind.Relative), TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Same(fixture.Time, api.Services.GetRequiredService<TimeProvider>());
    }
}