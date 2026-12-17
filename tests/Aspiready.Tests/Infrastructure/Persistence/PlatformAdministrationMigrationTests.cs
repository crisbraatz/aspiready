using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace Aspiready.Tests.Infrastructure.Persistence;

[Trait("Category", "Integration")]
public sealed class PlatformAdministrationMigrationTests
{
    [Fact]
    public async Task TheNameIndexExistsAndTheVersionDefaultsToOne()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        string connectionString = await CreateScratchDatabaseAsync(fixture, cancellationToken).ConfigureAwait(true);

        PlatformDbContext platform = new(PlatformDbContextOptions.Create(connectionString));
        await using (platform.ConfigureAwait(true))
        {
            await platform.Database.MigrateAsync(cancellationToken).ConfigureAwait(true);
        }

        long indexes = await Sql.ScalarAsync<long>(connectionString, $"SELECT count(*) FROM pg_indexes WHERE tablename = 'AspNetUsers' AND indexname = '{AccountConfiguration.NameIdIndexName}'", cancellationToken).ConfigureAwait(true);
        string? versionDefault = await Sql.ScalarAsync<string?>(connectionString, "SELECT column_default FROM information_schema.columns WHERE table_name = 'AspNetUsers' AND column_name = 'AdministrationVersion'", cancellationToken).ConfigureAwait(true);

        Assert.Equal(1, indexes);
        Assert.Equal("1", versionDefault);
    }

    private static async Task<string> CreateScratchDatabaseAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        string name = $"scratch_{Guid.CreateVersion7():N}";
        OrganizationConnectionFactory connections = new(fixture.ServerConnectionString, "tests");
        await using (connections.ConfigureAwait(false))
        {
            await PostgresDatabaseCreator.EnsureExistsAsync(connections.Maintenance, name, cancellationToken).ConfigureAwait(false);
        }

        return new NpgsqlConnectionStringBuilder(fixture.ServerConnectionString) { Database = name }.ConnectionString;
    }
}