using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

namespace Aspiready.Tests.Infrastructure.Persistence;

[Trait("Category", "Integration")]
public sealed class OrganizationNotesMigrationTests
{
    private const string PreviousMigration = "20261201193246_Initial";

    private const string TableCountSql = "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public' AND table_name IN ('Notes', 'OrganizationActivities')";

    private const string IndexCountSql = "SELECT count(*) FROM pg_indexes WHERE indexname IN ('IX_Notes_EditedAt_Id', 'IX_OrganizationActivities_SubjectId_OccurredAt')";

    [Fact]
    public async Task MigrationAddsTheNotesAndActivityTablesAndRevertsToInitial()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        string connectionString = await CreateScratchDatabaseAsync(fixture, cancellationToken).ConfigureAwait(true);

        OrganizationDbContext organization = OrganizationData.Open(connectionString);
        await using (organization.ConfigureAwait(true))
        {
            IMigrator migrator = organization.GetService<IMigrator>();

            await migrator.MigrateAsync(PreviousMigration, cancellationToken).ConfigureAwait(true);

            Assert.Equal(0, await Sql.ScalarAsync<long>(connectionString, TableCountSql, cancellationToken).ConfigureAwait(true));

            await organization.Database.MigrateAsync(cancellationToken).ConfigureAwait(true);

            Assert.Equal(2, await Sql.ScalarAsync<long>(connectionString, TableCountSql, cancellationToken).ConfigureAwait(true));
            Assert.Equal(2, await Sql.ScalarAsync<long>(connectionString, IndexCountSql, cancellationToken).ConfigureAwait(true));

            await migrator.MigrateAsync(PreviousMigration, cancellationToken).ConfigureAwait(true);

            Assert.Equal(0, await Sql.ScalarAsync<long>(connectionString, TableCountSql, cancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task NotesUseTheSystemRowVersionAndADescendingOrderIndex()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        string connectionString = await CreateScratchDatabaseAsync(fixture, cancellationToken).ConfigureAwait(true);

        OrganizationDbContext organization = OrganizationData.Open(connectionString);
        await using (organization.ConfigureAwait(true))
        {
            await organization.Database.MigrateAsync(cancellationToken).ConfigureAwait(true);
        }

        string definition = await Sql.ScalarAsync<string>(connectionString, "SELECT indexdef FROM pg_indexes WHERE indexname = 'IX_Notes_EditedAt_Id'", cancellationToken).ConfigureAwait(true);

        Assert.Contains("\"EditedAt\" DESC", definition, StringComparison.Ordinal);
        Assert.Contains("\"Id\" DESC", definition, StringComparison.Ordinal);
        Assert.Equal(0, await Sql.ScalarAsync<long>(connectionString, "SELECT count(*) FROM information_schema.columns WHERE table_name = 'Notes' AND column_name = 'Version'", cancellationToken).ConfigureAwait(true));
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