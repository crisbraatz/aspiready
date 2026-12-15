using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Accounts.SignIn;
using Aspiready.Core.Features.Accounts.Totp;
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
        "AccountEmailChanges",
        "AccountRecoveries",
        "AspNetUsers",
        "AspNetUserPasskeys",
        "AuditEntries",
        "DataProtectionKeys",
        "DatabaseLocations",
        "InstallationSecrets",
        "Invitations",
        "DeviceSessions",
        "Memberships",
        "Organizations",
        "PasskeyChallenges",
        "PlatformAdministrators",
        "SensitiveOperationGrants",
        "SignInChallenges",
        "TotpCodeUses",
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

    [Fact]
    public async Task DuplicateDeviceSessionTokenHashIsRejected()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Account account = NewAccount(fixture.Time.GetUtcNow());
            _ = platform.Users.Add(account);
            _ = platform.DeviceSessions.Add(NewDeviceSession(account.Id, "hash", fixture.Time.GetUtcNow()));
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(true);

            _ = platform.DeviceSessions.Add(NewDeviceSession(account.Id, "hash", fixture.Time.GetUtcNow()));

            DbUpdateException exception = await Assert.ThrowsAsync<DbUpdateException>(() => platform.SaveChangesAsync(cancellationToken)).ConfigureAwait(true);

            PostgresException postgres = Assert.IsType<PostgresException>(exception.InnerException);
            Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
            Assert.Equal("IX_DeviceSessions_TokenHash", postgres.ConstraintName);
        }
    }

    [Fact]
    public async Task ARepeatedTotpCodeForTheSameAccountIsRejectedButAnotherAccountMayUseIt()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        DateTimeOffset now = fixture.Time.GetUtcNow();

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Account first = NewAccount(now, "first@example.test");
            Account second = NewAccount(now, "second@example.test");
            platform.Users.AddRange(first, second);
            _ = platform.TotpCodeUses.Add(new TotpCodeUse { AccountId = first.Id, CodeHash = "code", UsedAt = now, ExpiresAt = now.AddMinutes(5) });
            _ = platform.TotpCodeUses.Add(new TotpCodeUse { AccountId = second.Id, CodeHash = "code", UsedAt = now, ExpiresAt = now.AddMinutes(5) });
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(true);

            Assert.Equal(2, await platform.TotpCodeUses.CountAsync(cancellationToken).ConfigureAwait(true));

            platform.ChangeTracker.Clear();
            _ = platform.TotpCodeUses.Add(new TotpCodeUse { AccountId = first.Id, CodeHash = "code", UsedAt = now, ExpiresAt = now.AddMinutes(5) });

            DbUpdateException exception = await Assert.ThrowsAsync<DbUpdateException>(() => platform.SaveChangesAsync(cancellationToken)).ConfigureAwait(true);

            Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }
    }

    [Fact]
    public async Task DeletingAnAccountCascadesToItsAuthenticationState()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Account account = await SeedAuthenticationStateAsync(platform, fixture.Time.GetUtcNow(), cancellationToken).ConfigureAwait(true);

            _ = await platform.Users.Where(candidate => candidate.Id == account.Id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(true);

            Assert.Equal(0, await CountAuthenticationStateAsync(platform, cancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task TheDatabaseResetEmptiesTheAuthenticationStateTables()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            _ = await SeedAuthenticationStateAsync(platform, fixture.Time.GetUtcNow(), cancellationToken).ConfigureAwait(true);
            Assert.Equal(4, await CountAuthenticationStateAsync(platform, cancellationToken).ConfigureAwait(true));

            await fixture.ResetAsync().ConfigureAwait(true);

            Assert.Equal(0, await CountAuthenticationStateAsync(platform, cancellationToken).ConfigureAwait(true));
        }
    }

    private static async Task<Account> SeedAuthenticationStateAsync(PlatformDbContext platform, DateTimeOffset now, CancellationToken cancellationToken)
    {
        Account account = NewAccount(now);

        _ = platform.Users.Add(account);
        _ = platform.DeviceSessions.Add(NewDeviceSession(account.Id, "hash", now));
        _ = platform.SignInChallenges.Add(new SignInChallenge { Id = Guid.CreateVersion7(), AccountId = account.Id, CreatedAt = now, ExpiresAt = now.AddMinutes(5) });
        _ = platform.SensitiveOperationGrants.Add(new SensitiveOperationGrant
        {
            Id = Guid.CreateVersion7(),
            AccountId = account.Id,
            Action = "totp.enable",
            State = GrantState.Pending,
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(5),
        });
        _ = platform.TotpCodeUses.Add(new TotpCodeUse { AccountId = account.Id, CodeHash = "code", UsedAt = now, ExpiresAt = now.AddMinutes(5) });
        _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return account;
    }

    private static async Task<int> CountAuthenticationStateAsync(PlatformDbContext platform, CancellationToken cancellationToken)
    {
        int sessions = await platform.DeviceSessions.CountAsync(cancellationToken).ConfigureAwait(false);
        int challenges = await platform.SignInChallenges.CountAsync(cancellationToken).ConfigureAwait(false);
        int grants = await platform.SensitiveOperationGrants.CountAsync(cancellationToken).ConfigureAwait(false);
        int codes = await platform.TotpCodeUses.CountAsync(cancellationToken).ConfigureAwait(false);

        return sessions + challenges + grants + codes;
    }

    private static Account NewAccount(DateTimeOffset now, string email = "person@example.test")
    {
        return new Account
        {
            Id = Guid.CreateVersion7(),
            UserName = email,
            Email = email,
            Name = "Person",
            Language = "en",
            Status = AccountStatus.Active,
            CreatedAt = now,
        };
    }

    private static DeviceSession NewDeviceSession(Guid accountId, string tokenHash, DateTimeOffset now)
    {
        return new DeviceSession
        {
            Id = Guid.CreateVersion7(),
            AccountId = accountId,
            TokenHash = tokenHash,
            Browser = "Chrome",
            OperatingSystem = "macOS",
            CreatedAt = now,
            LastUsedAt = now,
        };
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