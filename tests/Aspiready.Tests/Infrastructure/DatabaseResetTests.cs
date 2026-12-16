using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Tenancy;
using Aspiready.Tests.Support;

using Npgsql;

namespace Aspiready.Tests.Infrastructure;

[Trait("Category", "Integration")]
public sealed class DatabaseResetTests : IAsyncLifetime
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
    public async Task FirstProbeStartsEmpty()
    {
        await AssertEmptyThenInsertAsync();
    }

    [Fact]
    public async Task SecondProbeStartsEmpty()
    {
        await AssertEmptyThenInsertAsync();
    }

    [Fact]
    public async Task OrganizationMessageStorageStartsEmptyAfterTheReset()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Reset Co", "reset@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        string connectionString = new NpgsqlConnectionStringBuilder(fixture.ServerConnectionString) { Database = OrganizationDatabaseName.For(seeded.Organization.Id) }.ConnectionString;

        await Eventually.HoldsAsync(
            async () => await Sql.ScalarAsync<bool>(connectionString, "SELECT to_regclass('wolverine.wolverine_outgoing_envelopes') IS NOT NULL", cancellationToken).ConfigureAwait(false),
            "Wolverine creates the organization message storage").ConfigureAwait(true);

        await Sql.ExecuteAsync(connectionString, "INSERT INTO wolverine.wolverine_outgoing_envelopes (id, owner_id, destination, deliver_by, body, attempts, message_type) VALUES (gen_random_uuid(), 0, 'local://probe', NULL, '\\x00', 0, 'probe')", cancellationToken).ConfigureAwait(true);
        Assert.Equal(1, await Sql.ScalarAsync<long>(connectionString, "SELECT count(*) FROM wolverine.wolverine_outgoing_envelopes", cancellationToken).ConfigureAwait(true));

        await fixture.ResetAsync().ConfigureAwait(true);

        Assert.Equal(0, await Sql.ScalarAsync<long>(connectionString, "SELECT count(*) FROM wolverine.wolverine_outgoing_envelopes", cancellationToken).ConfigureAwait(true));
        Assert.Equal(0, await Sql.ScalarAsync<long>(connectionString, "SELECT count(*) FROM wolverine.wolverine_incoming_envelopes", cancellationToken).ConfigureAwait(true));
    }

    private static async Task AssertEmptyThenInsertAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);

        await Sql.ExecuteAsync(fixture.PlatformConnectionString, "CREATE TABLE IF NOT EXISTS public.reset_probe (id uuid PRIMARY KEY)", cancellationToken).ConfigureAwait(true);

        long rows = await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, "SELECT count(*) FROM public.reset_probe", cancellationToken).ConfigureAwait(true);

        Assert.Equal(0, rows);

        await Sql.ExecuteAsync(fixture.PlatformConnectionString, $"INSERT INTO public.reset_probe (id) VALUES ('{Guid.CreateVersion7()}')", cancellationToken).ConfigureAwait(true);
    }
}