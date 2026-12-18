using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace Aspiready.Tests.Infrastructure.Persistence;

[Trait("Category", "Integration")]
public sealed class MembersAndRolesMigrationTests
{
    [Fact]
    public async Task OnlyOnePendingMemberInvitationPerOrganizationAndEmail()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        string connectionString = await CreateScratchDatabaseAsync(fixture, cancellationToken).ConfigureAwait(true);

        PlatformDbContext platform = new(PlatformDbContextOptions.Create(connectionString));
        await using (platform.ConfigureAwait(true))
        {
            await platform.Database.MigrateAsync(cancellationToken).ConfigureAwait(true);

            Organization first = NewOrganization();
            Organization second = NewOrganization();
            _ = platform.Organizations.Add(first);
            _ = platform.Organizations.Add(second);
            _ = platform.Invitations.Add(NewInvitation(first.Id, "PERSON@EXAMPLE.TEST", InvitationState.Revoked));
            _ = platform.Invitations.Add(NewInvitation(first.Id, "PERSON@EXAMPLE.TEST", InvitationState.Pending));
            _ = platform.Invitations.Add(NewInvitation(first.Id, "OTHER@EXAMPLE.TEST", InvitationState.Pending));
            _ = platform.Invitations.Add(NewInvitation(second.Id, "PERSON@EXAMPLE.TEST", InvitationState.Pending));
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(true);

            _ = platform.Invitations.Add(NewInvitation(first.Id, "PERSON@EXAMPLE.TEST", InvitationState.Pending));

            DbUpdateException exception = await Assert.ThrowsAsync<DbUpdateException>(() => platform.SaveChangesAsync(cancellationToken)).ConfigureAwait(true);

            PostgresException postgres = Assert.IsType<PostgresException>(exception.InnerException);
            Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
            Assert.Equal(InvitationConfiguration.PendingMemberIndexName, postgres.ConstraintName);
        }
    }

    [Fact]
    public async Task AMemberInvitationNeverCollidesWithTheResponsiblePersonInvitation()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        string connectionString = await CreateScratchDatabaseAsync(fixture, cancellationToken).ConfigureAwait(true);

        PlatformDbContext platform = new(PlatformDbContextOptions.Create(connectionString));
        await using (platform.ConfigureAwait(true))
        {
            await platform.Database.MigrateAsync(cancellationToken).ConfigureAwait(true);

            Organization organization = NewOrganization();
            _ = platform.Organizations.Add(organization);
            _ = platform.Invitations.Add(NewInvitation(organization.Id, "OWNER@EXAMPLE.TEST", InvitationState.Pending, InvitationKind.Organization));
            _ = platform.Invitations.Add(NewInvitation(organization.Id, "OWNER@EXAMPLE.TEST", InvitationState.Pending));
            _ = platform.Invitations.Add(NewInvitation(organization.Id, "COLLEAGUE@EXAMPLE.TEST", InvitationState.Pending));

            Assert.Equal(4, await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task TheMembershipIndexesExistAndTheRowVersionIsTheSystemColumn()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        string connectionString = await CreateScratchDatabaseAsync(fixture, cancellationToken).ConfigureAwait(true);

        PlatformDbContext platform = new(PlatformDbContextOptions.Create(connectionString));
        await using (platform.ConfigureAwait(true))
        {
            await platform.Database.MigrateAsync(cancellationToken).ConfigureAwait(true);
        }

        long indexes = await Sql.ScalarAsync<long>(connectionString, $"SELECT count(*) FROM pg_indexes WHERE tablename = 'Memberships' AND indexname = '{MembershipConfiguration.OrganizationStatusIndexName}'", cancellationToken).ConfigureAwait(true);
        long versionColumns = await Sql.ScalarAsync<long>(connectionString, "SELECT count(*) FROM information_schema.columns WHERE table_name = 'Memberships' AND column_name = 'Version'", cancellationToken).ConfigureAwait(true);

        Assert.Equal(1, indexes);
        Assert.Equal(0, versionColumns);
    }

    [Fact]
    public void MemberInvitationsAreValidForTwentyFourHoursByDefault()
    {
        Assert.Equal(TimeSpan.FromHours(24), new InvitationOptions().MemberValidity);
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

    private static Organization NewOrganization()
    {
        return new Organization
        {
            Id = Guid.CreateVersion7(),
            Status = OrganizationStatus.Active,
            CreatedAt = IntegrationFixture.StartInstant,
        };
    }

    private static Invitation NewInvitation(Guid organizationId, string normalizedEmail, InvitationState state, InvitationKind kind = InvitationKind.Member)
    {
        return new Invitation
        {
            Id = Guid.CreateVersion7(),
            Kind = kind,
            Email = normalizedEmail,
            NormalizedEmail = normalizedEmail,
            OrganizationId = organizationId,
            OrganizationRole = MembershipRole.Member,
            State = state,
            Language = "en",
            CreatedAt = IntegrationFixture.StartInstant,
            ExpiresAt = IntegrationFixture.StartInstant.AddDays(1),
        };
    }
}