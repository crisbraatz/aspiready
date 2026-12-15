using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

namespace Aspiready.Tests.Infrastructure.Persistence;

[Trait("Category", "Integration")]
public sealed class ProfileAndAccountMigrationTests
{
    private const string PreviousMigration = "20261209052227_PlatformAdministration";

    private const string ColumnSql = "SELECT concat(data_type, '|', coalesce(character_maximum_length::text, ''), '|', is_nullable, '|', coalesce(column_default, '')) FROM information_schema.columns WHERE table_name = 'AspNetUsers' AND column_name = @name";

    [Fact]
    public async Task ExistingAccountsGetTheSystemAppearanceVersionOneAndNoPhotoOrDeletion()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        string connectionString = await CreateScratchDatabaseAsync(fixture, cancellationToken).ConfigureAwait(true);
        Guid existing = Guid.CreateVersion7();

        PlatformDbContext platform = new(PlatformDbContextOptions.Create(connectionString));
        await using (platform.ConfigureAwait(true))
        {
            await platform.GetService<IMigrator>().MigrateAsync(PreviousMigration, cancellationToken).ConfigureAwait(true);
            await Sql.ExecuteAsync(connectionString, InsertAccount(existing), cancellationToken).ConfigureAwait(true);

            await platform.Database.MigrateAsync(cancellationToken).ConfigureAwait(true);

            Account account = await platform.Users.AsNoTracking().SingleAsync(candidate => candidate.Id == existing, cancellationToken).ConfigureAwait(true);

            Assert.Equal(AccountAppearance.System, account.Appearance);
            Assert.Equal(1, account.ProfileVersion);
            Assert.Null(account.PhotoObjectId);
            Assert.Null(account.PhotoContentType);
            Assert.Null(account.DeletedAt);
            Assert.Equal(AccountStatus.Active, account.Status);
        }
    }

    [Fact]
    public async Task TheNewColumnsHaveTheExpectedTypesLengthsAndDefaults()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        string connectionString = await CreateMigratedScratchDatabaseAsync(fixture, cancellationToken).ConfigureAwait(true);

        Assert.Equal("character varying|16|NO|'System'::character varying", await ColumnAsync(connectionString, "Appearance", cancellationToken).ConfigureAwait(true));
        Assert.Equal("uuid||YES|", await ColumnAsync(connectionString, "PhotoObjectId", cancellationToken).ConfigureAwait(true));
        Assert.Equal("character varying|32|YES|", await ColumnAsync(connectionString, "PhotoContentType", cancellationToken).ConfigureAwait(true));
        Assert.Equal("integer||NO|1", await ColumnAsync(connectionString, "ProfileVersion", cancellationToken).ConfigureAwait(true));
        Assert.Equal("timestamp with time zone||YES|", await ColumnAsync(connectionString, "DeletedAt", cancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task TheEmailChangeTableAllowsOnePendingChangePerAccountAndCascadesWithTheAccount()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        string connectionString = await CreateMigratedScratchDatabaseAsync(fixture, cancellationToken).ConfigureAwait(true);
        Guid accountId = Guid.CreateVersion7();
        await Sql.ExecuteAsync(connectionString, InsertAccount(accountId), cancellationToken).ConfigureAwait(true);
        await Sql.ExecuteAsync(connectionString, InsertEmailChange(accountId), cancellationToken).ConfigureAwait(true);

        PostgresException exception = await Assert.ThrowsAsync<PostgresException>(() => Sql.ExecuteAsync(connectionString, InsertEmailChange(accountId), cancellationToken)).ConfigureAwait(true);

        Assert.Equal(PostgresErrorCodes.UniqueViolation, exception.SqlState);
        Assert.Equal("IX_AccountEmailChanges_AccountId", exception.ConstraintName);

        await Sql.ExecuteAsync(connectionString, $"""DELETE FROM "AspNetUsers" WHERE "Id" = '{accountId}'""", cancellationToken).ConfigureAwait(true);

        Assert.Equal(0L, await Sql.ScalarAsync<long>(connectionString, """SELECT count(*) FROM "AccountEmailChanges" """, cancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task TheMigrationRevertsWithoutTouchingExistingAccounts()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        string connectionString = await CreateScratchDatabaseAsync(fixture, cancellationToken).ConfigureAwait(true);
        Guid existing = Guid.CreateVersion7();

        PlatformDbContext platform = new(PlatformDbContextOptions.Create(connectionString));
        await using (platform.ConfigureAwait(true))
        {
            await platform.Database.MigrateAsync(cancellationToken).ConfigureAwait(true);
            await Sql.ExecuteAsync(connectionString, InsertAccount(existing), cancellationToken).ConfigureAwait(true);

            await platform.GetService<IMigrator>().MigrateAsync(PreviousMigration, cancellationToken).ConfigureAwait(true);
        }

        Assert.Equal(1L, await Sql.ScalarAsync<long>(connectionString, $"""SELECT count(*) FROM "AspNetUsers" WHERE "Id" = '{existing}'""", cancellationToken).ConfigureAwait(true));
        Assert.Equal(0L, await Sql.ScalarAsync<long>(connectionString, "SELECT count(*) FROM information_schema.columns WHERE table_name = 'AspNetUsers' AND column_name IN ('Appearance', 'PhotoObjectId', 'PhotoContentType', 'ProfileVersion', 'DeletedAt')", cancellationToken).ConfigureAwait(true));
        Assert.Equal(0L, await Sql.ScalarAsync<long>(connectionString, "SELECT count(*) FROM information_schema.tables WHERE table_name = 'AccountEmailChanges'", cancellationToken).ConfigureAwait(true));
    }

    private static string InsertAccount(Guid id)
    {
        return $"""
            INSERT INTO "AspNetUsers" ("Id", "Name", "Language", "Status", "CreatedAt", "UserName", "NormalizedUserName", "Email", "NormalizedEmail", "EmailConfirmed", "PhoneNumberConfirmed", "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
            VALUES ('{id}', 'existing', 'en', 'Active', now(), 'existing@example.test', 'EXISTING@EXAMPLE.TEST', 'existing@example.test', 'EXISTING@EXAMPLE.TEST', true, false, false, false, 0);
            """;
    }

    private static string InsertEmailChange(Guid accountId)
    {
        return $"""
            INSERT INTO "AccountEmailChanges" ("Id", "AccountId", "NewEmail", "NormalizedNewEmail", "AddressInUse", "State", "CodeRequestedAt", "FailedAttempts", "Language", "CreatedAt", "ExpiresAt")
            VALUES ('{Guid.CreateVersion7()}', '{accountId}', 'new@example.test', 'NEW@EXAMPLE.TEST', false, 'CodePending', now(), 0, 'en', now(), now() + interval '15 minutes');
            """;
    }

    private static async Task<string?> ColumnAsync(string connectionString, string column, CancellationToken cancellationToken)
    {
        NpgsqlDataSource dataSource = NpgsqlDataSource.Create(connectionString);
        await using (dataSource.ConfigureAwait(false))
        {
            NpgsqlCommand command = dataSource.CreateCommand(ColumnSql);
            await using (command.ConfigureAwait(false))
            {
                _ = command.Parameters.AddWithValue("name", column);

                return (string?)await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static async Task<string> CreateMigratedScratchDatabaseAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        string connectionString = await CreateScratchDatabaseAsync(fixture, cancellationToken).ConfigureAwait(false);

        PlatformDbContext platform = new(PlatformDbContextOptions.Create(connectionString));
        await using (platform.ConfigureAwait(false))
        {
            await platform.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
        }

        return connectionString;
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