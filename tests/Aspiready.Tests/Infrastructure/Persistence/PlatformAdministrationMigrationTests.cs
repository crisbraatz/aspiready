using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

namespace Aspiready.Tests.Infrastructure.Persistence;

[Trait("Category", "Integration")]
public sealed class PlatformAdministrationMigrationTests
{
    private const string PreviousMigration = "20261208155126_MembersAndRoles";

    [Fact]
    public async Task MigrationBackfillsLastAccessFromSessionsThenSignInAuditThenNothing()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        string connectionString = await CreateScratchDatabaseAsync(fixture, cancellationToken).ConfigureAwait(true);
        Guid withSessions = Guid.CreateVersion7();
        Guid withAudit = Guid.CreateVersion7();
        Guid withNothing = Guid.CreateVersion7();

        PlatformDbContext platform = new(PlatformDbContextOptions.Create(connectionString));
        await using (platform.ConfigureAwait(true))
        {
            await platform.GetService<IMigrator>().MigrateAsync(PreviousMigration, cancellationToken).ConfigureAwait(true);

            await Sql.ExecuteAsync(connectionString, $"""
                {InsertAccount(withSessions, "sessions")}
                {InsertAccount(withAudit, "audit")}
                {InsertAccount(withNothing, "nothing")}
                INSERT INTO "DeviceSessions" ("Id", "AccountId", "TokenHash", "Browser", "OperatingSystem", "CreatedAt", "LastUsedAt")
                VALUES ('{Guid.CreateVersion7()}', '{withSessions}', 'one', 'Chrome', 'macOS', timestamptz '2026-03-01 10:00:00+00', timestamptz '2026-03-02 10:00:00+00'),
                       ('{Guid.CreateVersion7()}', '{withSessions}', 'two', 'Chrome', 'macOS', timestamptz '2026-03-01 10:00:00+00', timestamptz '2026-03-05 10:00:00+00');
                INSERT INTO "AuditEntries" ("Id", "OccurredAt", "ActorAccountId", "Action")
                VALUES ('{Guid.CreateVersion7()}', timestamptz '2026-02-01 08:00:00+00', '{withSessions}', 'SignedIn'),
                       ('{Guid.CreateVersion7()}', timestamptz '2026-02-01 08:00:00+00', '{withAudit}', 'SignedIn'),
                       ('{Guid.CreateVersion7()}', timestamptz '2026-02-09 08:00:00+00', '{withAudit}', 'SignedIn'),
                       ('{Guid.CreateVersion7()}', timestamptz '2026-02-20 08:00:00+00', '{withAudit}', 'SignedOut'),
                       ('{Guid.CreateVersion7()}', timestamptz '2026-02-20 08:00:00+00', '{withNothing}', 'SignedOut');
                """, cancellationToken).ConfigureAwait(true);

            await platform.Database.MigrateAsync(cancellationToken).ConfigureAwait(true);

            Dictionary<Guid, Account> accounts = await platform.Users.AsNoTracking().ToDictionaryAsync(account => account.Id, cancellationToken).ConfigureAwait(true);

            Assert.Equal(new DateTimeOffset(2026, 3, 5, 10, 0, 0, TimeSpan.Zero), accounts[withSessions].LastAccessAt);
            Assert.Equal(new DateTimeOffset(2026, 2, 9, 8, 0, 0, TimeSpan.Zero), accounts[withAudit].LastAccessAt);
            Assert.Null(accounts[withNothing].LastAccessAt);
            Assert.All(accounts.Values, account => Assert.Equal(1, account.AdministrationVersion));
        }
    }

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

    private static string InsertAccount(Guid id, string name)
    {
        return $"""
            INSERT INTO "AspNetUsers" ("Id", "Name", "Language", "Status", "CreatedAt", "UserName", "NormalizedUserName", "Email", "NormalizedEmail", "EmailConfirmed", "PhoneNumberConfirmed", "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
            VALUES ('{id}', '{name}', 'en', 'Active', now(), '{name}@example.test', '{name.ToUpperInvariant()}@EXAMPLE.TEST', '{name}@example.test', '{name.ToUpperInvariant()}@EXAMPLE.TEST', true, false, false, false, 0);
            """;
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