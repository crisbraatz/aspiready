using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

namespace Aspiready.Tests.Infrastructure.Persistence;

[Trait("Category", "Integration")]
public sealed class OrganizationsMigrationTests
{
    private const string PreviousMigration = "20261205024227_AccountRecovery";

    [Fact]
    public async Task MigrationAppliesOverExistingDataAndKeepsIt()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        string connectionString = await CreateScratchDatabaseAsync(fixture, cancellationToken).ConfigureAwait(true);
        Guid organizationId = Guid.CreateVersion7();

        PlatformDbContext platform = new(PlatformDbContextOptions.Create(connectionString));
        await using (platform.ConfigureAwait(true))
        {
            await platform.GetService<IMigrator>().MigrateAsync(PreviousMigration, cancellationToken).ConfigureAwait(true);

            await Sql.ExecuteAsync(connectionString, $"""
                INSERT INTO "Organizations" ("Id", "Name", "Status", "IsInitial", "CreatedAt") VALUES ('{organizationId}', 'Existing', 'Active', true, now());
                INSERT INTO "Invitations" ("Id", "Kind", "Email", "NormalizedEmail", "OrganizationId", "GrantsPlatformAdministrator", "OrganizationRole", "State", "Language", "CreatedAt", "ExpiresAt")
                VALUES ('{Guid.CreateVersion7()}', 'Installer', 'installer@example.test', 'INSTALLER@EXAMPLE.TEST', '{organizationId}', true, 'Administrator', 'Pending', 'en', now(), now() + interval '1 day');
                """, cancellationToken).ConfigureAwait(true);

            await platform.Database.MigrateAsync(cancellationToken).ConfigureAwait(true);

            Organization organization = await platform.Organizations.SingleAsync(cancellationToken).ConfigureAwait(true);

            Assert.Equal("Existing", organization.Name);
            Assert.Null(organization.NormalizedName);
            Assert.Null(organization.LogoObjectId);
            Assert.Null(organization.LogoContentType);
            Assert.Null(organization.ConfiguredAt);
            _ = await platform.Invitations.SingleAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task NormalizedNamesAreUniqueButMissingNamesAreNot()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        string connectionString = await CreateScratchDatabaseAsync(fixture, cancellationToken).ConfigureAwait(true);

        PlatformDbContext platform = new(PlatformDbContextOptions.Create(connectionString));
        await using (platform.ConfigureAwait(true))
        {
            await platform.Database.MigrateAsync(cancellationToken).ConfigureAwait(true);

            _ = platform.Organizations.Add(NewOrganization(normalizedName: null));
            _ = platform.Organizations.Add(NewOrganization(normalizedName: null));
            _ = platform.Organizations.Add(NewOrganization("ACME"));
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(true);

            _ = platform.Organizations.Add(NewOrganization("ACME"));

            DbUpdateException exception = await Assert.ThrowsAsync<DbUpdateException>(() => platform.SaveChangesAsync(cancellationToken)).ConfigureAwait(true);

            PostgresException postgres = Assert.IsType<PostgresException>(exception.InnerException);
            Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
            Assert.Equal(OrganizationConfiguration.NormalizedNameIndexName, postgres.ConstraintName);
        }
    }

    [Fact]
    public async Task OnlyOnePendingOrganizationInvitationPerOrganization()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        string connectionString = await CreateScratchDatabaseAsync(fixture, cancellationToken).ConfigureAwait(true);

        PlatformDbContext platform = new(PlatformDbContextOptions.Create(connectionString));
        await using (platform.ConfigureAwait(true))
        {
            await platform.Database.MigrateAsync(cancellationToken).ConfigureAwait(true);

            Organization first = NewOrganization(normalizedName: null);
            Organization second = NewOrganization(normalizedName: null);
            _ = platform.Organizations.Add(first);
            _ = platform.Organizations.Add(second);
            _ = platform.Invitations.Add(NewInvitation(first.Id, InvitationState.Revoked));
            _ = platform.Invitations.Add(NewInvitation(first.Id, InvitationState.Pending));
            _ = platform.Invitations.Add(NewInvitation(second.Id, InvitationState.Pending));
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(true);

            _ = platform.Invitations.Add(NewInvitation(first.Id, InvitationState.Pending));

            DbUpdateException exception = await Assert.ThrowsAsync<DbUpdateException>(() => platform.SaveChangesAsync(cancellationToken)).ConfigureAwait(true);

            PostgresException postgres = Assert.IsType<PostgresException>(exception.InnerException);
            Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
            Assert.Equal(InvitationConfiguration.PendingOrganizationIndexName, postgres.ConstraintName);
        }
    }

    [Fact]
    public async Task TheForeignKeyIndexOnInvitationsIsKept()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        string connectionString = await CreateScratchDatabaseAsync(fixture, cancellationToken).ConfigureAwait(true);

        PlatformDbContext platform = new(PlatformDbContextOptions.Create(connectionString));
        await using (platform.ConfigureAwait(true))
        {
            await platform.Database.MigrateAsync(cancellationToken).ConfigureAwait(true);
        }

        long indexes = await Sql.ScalarAsync<long>(connectionString, "SELECT count(*) FROM pg_indexes WHERE tablename = 'Invitations' AND indexname IN ('IX_Invitations_OrganizationId', 'IX_Invitations_PendingOrganization')", cancellationToken).ConfigureAwait(true);

        Assert.Equal(2, indexes);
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

    private static Organization NewOrganization(string? normalizedName)
    {
        return new Organization
        {
            Id = Guid.CreateVersion7(),
            Name = normalizedName,
            NormalizedName = normalizedName,
            Status = OrganizationStatus.NeedsConfiguration,
            CreatedAt = IntegrationFixture.StartInstant,
        };
    }

    private static Invitation NewInvitation(Guid organizationId, InvitationState state)
    {
        return new Invitation
        {
            Id = Guid.CreateVersion7(),
            Kind = InvitationKind.Organization,
            Email = "owner@example.test",
            NormalizedEmail = "OWNER@EXAMPLE.TEST",
            OrganizationId = organizationId,
            OrganizationRole = MembershipRole.Administrator,
            State = state,
            Language = "en",
            CreatedAt = IntegrationFixture.StartInstant,
            ExpiresAt = IntegrationFixture.StartInstant.AddDays(1),
        };
    }
}