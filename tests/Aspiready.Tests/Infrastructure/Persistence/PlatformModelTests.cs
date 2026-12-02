using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Npgsql;

namespace Aspiready.Tests.Infrastructure.Persistence;

[Trait("Category", "Integration")]
public sealed class PlatformModelTests : IAsyncLifetime
{
    private const string TableCountSql = "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public' AND table_name = ANY(@names)";

    private const string WolverineTablesSql = "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'wolverine'";

    private static readonly string[] ExpectedTables =
    [
        "AspNetUsers",
        "AspNetUserPasskeys",
        "AuditEntries",
        "DataProtectionKeys",
        "DatabaseLocations",
        "InstallationSecrets",
        "Invitations",
        "Memberships",
        "Organizations",
        "PlatformAdministrators",
    ];

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task MigrationsCreateThePlatformSchemaOnAnEmptyDatabase()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        string scratchName = $"scratch_{Guid.CreateVersion7():N}";

        OrganizationConnectionFactory connections = new(fixture.ServerConnectionString, "tests");
        await using (connections.ConfigureAwait(true))
        {
            await PostgresDatabaseCreator.EnsureExistsAsync(connections.Maintenance, scratchName, cancellationToken).ConfigureAwait(true);

            NpgsqlConnectionStringBuilder scratch = new(fixture.ServerConnectionString) { Database = scratchName };
            NpgsqlDataSource dataSource = NpgsqlDataSource.Create(scratch.ConnectionString);
            await using (dataSource.ConfigureAwait(true))
            {
                await new PlatformDatabaseInitializer(connections, dataSource).EnsureAsync(cancellationToken).ConfigureAwait(true);
                await new PlatformDatabaseInitializer(connections, dataSource).EnsureAsync(cancellationToken).ConfigureAwait(true);

                NpgsqlCommand tables = dataSource.CreateCommand(TableCountSql);
                await using (tables.ConfigureAwait(true))
                {
                    _ = tables.Parameters.AddWithValue("names", ExpectedTables);

                    Assert.Equal(ExpectedTables.Length, (long)(await tables.ExecuteScalarAsync(cancellationToken).ConfigureAwait(true))!);
                }

                NpgsqlCommand wolverine = dataSource.CreateCommand(WolverineTablesSql);
                await using (wolverine.ConfigureAwait(true))
                {
                    Assert.Equal(0L, (long)(await wolverine.ExecuteScalarAsync(cancellationToken).ConfigureAwait(true))!);
                }
            }
        }
    }

    [Fact]
    public async Task ModelHasNoPendingChangesForStandaloneAndHostBuiltContexts()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        PlatformDbContext standalone = PlatformData.Open(fixture);
        await using (standalone.ConfigureAwait(true))
        {
            Assert.False(standalone.Database.HasPendingModelChanges());
        }

        AsyncServiceScope scope = worker.Services.CreateAsyncScope();
        await using (scope.ConfigureAwait(true))
        {
            PlatformDbContext hosted = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();

            Assert.False(hosted.Database.HasPendingModelChanges());
        }
    }

    [Fact]
    public async Task SecondPendingInstallerInvitationIsRejected()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Organization organization = new() { Id = Guid.CreateVersion7(), Status = OrganizationStatus.NeedsConfiguration, IsInitial = true, CreatedAt = fixture.Time.GetUtcNow() };
            _ = platform.Organizations.Add(organization);
            _ = platform.Invitations.Add(NewInvitation(organization.Id, fixture.Time.GetUtcNow(), InvitationState.Expired));
            _ = platform.Invitations.Add(NewInvitation(organization.Id, fixture.Time.GetUtcNow(), InvitationState.Pending));
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(true);

            _ = platform.Invitations.Add(NewInvitation(organization.Id, fixture.Time.GetUtcNow(), InvitationState.Pending));

            DbUpdateException exception = await Assert.ThrowsAsync<DbUpdateException>(() => platform.SaveChangesAsync(cancellationToken)).ConfigureAwait(true);

            PostgresException postgres = Assert.IsType<PostgresException>(exception.InnerException);
            Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
            Assert.Equal("IX_Invitations_PendingInstaller", postgres.ConstraintName);
        }
    }

    [Fact]
    public async Task SecondInitialOrganizationIsRejected()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            _ = platform.Organizations.Add(new Organization { Id = Guid.CreateVersion7(), IsInitial = true, CreatedAt = fixture.Time.GetUtcNow() });
            _ = platform.Organizations.Add(new Organization { Id = Guid.CreateVersion7(), IsInitial = true, CreatedAt = fixture.Time.GetUtcNow() });

            DbUpdateException exception = await Assert.ThrowsAsync<DbUpdateException>(() => platform.SaveChangesAsync(cancellationToken)).ConfigureAwait(true);

            Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }
    }

    private static Invitation NewInvitation(Guid organizationId, DateTimeOffset now, InvitationState state)
    {
        return new Invitation
        {
            Id = Guid.CreateVersion7(),
            Kind = InvitationKind.Installer,
            Email = "installer@example.test",
            NormalizedEmail = "INSTALLER@EXAMPLE.TEST",
            OrganizationId = organizationId,
            GrantsPlatformAdministrator = true,
            OrganizationRole = MembershipRole.Administrator,
            State = state,
            Language = "en",
            CreatedAt = now,
            ExpiresAt = now.AddHours(24),
        };
    }
}