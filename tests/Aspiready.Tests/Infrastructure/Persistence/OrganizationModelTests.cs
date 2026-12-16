using Aspiready.Core.Features.Notes;
using Aspiready.Core.Features.Organizations.Activity;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace Aspiready.Tests.Infrastructure.Persistence;

[Trait("Category", "Integration")]
public sealed class OrganizationModelTests : IAsyncLifetime
{
    private const string TableNamesSql = "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE' AND table_name <> '__EFMigrationsHistory' ORDER BY table_name";

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task MigrationsCreateTheOrganizationSchemaOnAnEmptyDatabase()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        string connectionString = await CreateScratchDatabaseAsync(fixture, cancellationToken).ConfigureAwait(true);

        OrganizationDbContext organization = OrganizationData.Open(connectionString);
        await using (organization.ConfigureAwait(true))
        {
            await organization.Database.MigrateAsync(cancellationToken).ConfigureAwait(true);
            await organization.Database.MigrateAsync(cancellationToken).ConfigureAwait(true);
        }

        string[] tables = await TableNamesAsync(connectionString, cancellationToken).ConfigureAwait(true);

        Assert.Equal(["Notes", "OrganizationActivities"], tables);
    }

    [Fact]
    public async Task OrganizationModelHasNoPendingChangesAndTheSchemaVersionIsTheLatestMigration()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);

        OrganizationDbContext organization = OrganizationData.Open(fixture.ServerConnectionString);
        await using (organization.ConfigureAwait(true))
        {
            Assert.False(organization.Database.HasPendingModelChanges());
            Assert.Equal(organization.Database.GetMigrations().Last(), OrganizationSchema.CurrentVersion);
        }
    }

    [Fact]
    public async Task PlatformModelHasNoOrganizationTablesAndOrganizationModelHasNoPlatformTables()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Null(platform.Model.FindEntityType(typeof(Note)));
            Assert.Null(platform.Model.FindEntityType(typeof(OrganizationActivity)));
        }

        OrganizationDbContext organization = OrganizationData.Open(fixture.ServerConnectionString);
        await using (organization.ConfigureAwait(true))
        {
            string[] entities = [.. organization.Model.GetEntityTypes().Select(entity => entity.ClrType.Name).Order(StringComparer.Ordinal)];

            Assert.Equal(["Note", "OrganizationActivity"], entities);
        }
    }

    private static async Task<string[]> TableNamesAsync(string connectionString, CancellationToken cancellationToken)
    {
        NpgsqlDataSource dataSource = NpgsqlDataSource.Create(connectionString);
        await using (dataSource.ConfigureAwait(false))
        {
            NpgsqlCommand command = dataSource.CreateCommand(TableNamesSql);
            await using (command.ConfigureAwait(false))
            {
                NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                await using (reader.ConfigureAwait(false))
                {
                    List<string> names = [];

                    while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    {
                        names.Add(reader.GetString(0));
                    }

                    return [.. names];
                }
            }
        }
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