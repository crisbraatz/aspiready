using System.Text.RegularExpressions;

using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Platform.Bootstrap.RunBootstrap;
using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Storage;
using Aspiready.Core.Infrastructure.Tenancy;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Infrastructure.Storage;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Npgsql;

namespace Aspiready.Tests.Features.Platform.Bootstrap.RunBootstrap;

[Trait("Category", "Integration")]
public sealed partial class BootstrapRunnerTests : IAsyncLifetime
{
    private const string InstallerEmail = "installer@example.test";

    private const string OrganizationDatabasesSql = "SELECT count(*) FROM pg_database WHERE datname LIKE 'org\\_%'";

    private const string MigrationHistorySql = "SELECT count(*) FROM public.\"__EFMigrationsHistory\"";

    private const string InitialOrganizationMigration = "20261201193246_Initial";

    private const string NotesTablesSql = "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public' AND table_name IN ('Notes', 'OrganizationActivities')";

    private const string OrganizationOutboxTableSql = "SELECT count(*) FROM information_schema.tables WHERE table_name IN ('wolverine_outgoing_envelopes', 'wolverine_incoming_envelopes')";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        _ = await fixture.GetWorkerAsync().ConfigureAwait(false);

        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task FirstRunCreatesTheOrganizationItsDatabaseTheInvitationAndTheEmail()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        BootstrapResult result = await BootstrapTestSupport.CreateRunner(worker, fixture, new BootstrapOptions { InstallerEmail = InstallerEmail })
            .RunAsync(cancellationToken).ConfigureAwait(true);

        Assert.True(result.Succeeded);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Organization organization = await platform.Organizations.SingleAsync(cancellationToken).ConfigureAwait(true);
            DatabaseLocation location = await platform.DatabaseLocations.SingleAsync(cancellationToken).ConfigureAwait(true);
            Invitation invitation = await platform.Invitations.SingleAsync(cancellationToken).ConfigureAwait(true);

            Assert.True(organization.IsInitial);
            Assert.Equal(OrganizationStatus.NeedsConfiguration, organization.Status);
            Assert.Equal(OrganizationDatabaseName.For(organization.Id), location.DatabaseName);
            Assert.False(string.IsNullOrEmpty(location.SchemaVersion));
            _ = Assert.NotNull(location.LastMigratedAt);
            Assert.Null(location.LastFailure);
            Assert.Equal(InvitationKind.Installer, invitation.Kind);
            Assert.Equal(InvitationState.Pending, invitation.State);
            Assert.True(invitation.GrantsPlatformAdministrator);
            Assert.Equal(MembershipRole.Administrator, invitation.OrganizationRole);
            Assert.Equal(organization.Id, invitation.OrganizationId);
            Assert.Equal(fixture.Time.GetUtcNow().AddHours(24), invitation.ExpiresAt);
            Assert.Equal(1, await platform.InstallationSecrets.CountAsync(cancellationToken).ConfigureAwait(true));

            string[] actions = await platform.AuditEntries.Select(entry => entry.Action).OrderBy(action => action).ToArrayAsync(cancellationToken).ConfigureAwait(true);

            Assert.Contains(AuditActions.BootstrapCompleted, actions, StringComparer.Ordinal);
            Assert.Contains(AuditActions.InvitationPrepared, actions, StringComparer.Ordinal);

            NpgsqlConnectionStringBuilder organizationConnection = new(fixture.ServerConnectionString) { Database = location.DatabaseName };

            Assert.Equal(OrganizationData.MigrationCount(), await Sql.ScalarAsync<long>(organizationConnection.ConnectionString, MigrationHistorySql, cancellationToken).ConfigureAwait(true));
        }

        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the installer invitation e-mail is delivered").ConfigureAwait(true);

        Assert.Equal(InstallerEmail, fixture.Emails.Delivered[0].RecipientAddress);
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(InstallerEmail, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-address")]
    public async Task MissingOrInvalidInstallerEmailFailsNamingTheSettingNeverTheValue(string? installerEmail)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        BootstrapResult result = await BootstrapTestSupport.CreateRunner(worker, fixture, new BootstrapOptions { InstallerEmail = installerEmail })
            .RunAsync(cancellationToken).ConfigureAwait(true);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Contains("Bootstrap__InstallerEmail", StringComparison.Ordinal));

        if (!string.IsNullOrWhiteSpace(installerEmail))
        {
            Assert.DoesNotContain(result.Diagnostics, diagnostic => diagnostic.Contains(installerEmail, StringComparison.Ordinal));
            Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(installerEmail, StringComparison.Ordinal));
        }

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(0, await platform.Organizations.CountAsync(cancellationToken).ConfigureAwait(true));
            Assert.Equal(0, await platform.Invitations.CountAsync(cancellationToken).ConfigureAwait(true));
        }

        Assert.Equal(0, await PlatformData.OutgoingEnvelopesAsync(fixture, cancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task UnreachableObjectStorageFailsNamingTheSettingsAndWritesNothing()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        ObjectStorage unreachable = StorageTestSupport.Create(fixture, "http://127.0.0.1:1", bootstrapTimeout: TimeSpan.FromMilliseconds(500));

        BootstrapResult result = await BootstrapTestSupport.CreateRunner(worker, fixture, new BootstrapOptions { InstallerEmail = InstallerEmail }, storage: unreachable)
            .RunAsync(cancellationToken).ConfigureAwait(true);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Contains("Storage__ServiceUrl", StringComparison.Ordinal) && diagnostic.Contains("Storage__Bucket", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Diagnostics, diagnostic => diagnostic.Contains("127.0.0.1", StringComparison.Ordinal));

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(0, await platform.Organizations.CountAsync(cancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task FirstRunCreatesTheMissingBucket()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        ObjectStorage storage = StorageTestSupport.Create(fixture, bucket: "bootstrap-" + Guid.NewGuid().ToString("N"));

        BootstrapResult result = await BootstrapTestSupport.CreateRunner(worker, fixture, new BootstrapOptions { InstallerEmail = InstallerEmail }, storage: storage)
            .RunAsync(cancellationToken).ConfigureAwait(true);

        Assert.True(result.Succeeded);
        Assert.True(await storage.CanReachBucketAsync(cancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task UnsupportedInstallerLanguageFailsNamingTheSetting()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        BootstrapResult result = await BootstrapTestSupport.CreateRunner(worker, fixture, new BootstrapOptions { InstallerEmail = InstallerEmail, InstallerLanguage = "fr" })
            .RunAsync(cancellationToken).ConfigureAwait(true);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Contains("Bootstrap__InstallerLanguage", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RunningAgainCreatesNothingNew()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        BootstrapRunner runner = BootstrapTestSupport.CreateRunner(worker, fixture, new BootstrapOptions { InstallerEmail = InstallerEmail });

        Assert.True((await runner.RunAsync(cancellationToken).ConfigureAwait(true)).Succeeded);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the first e-mail is delivered").ConfigureAwait(true);
        Assert.True((await runner.RunAsync(cancellationToken).ConfigureAwait(true)).Succeeded);

        await AssertSingleSetupAsync(fixture, expectedEmails: 1, cancellationToken).ConfigureAwait(true);
    }

    [Fact]
    public async Task ConcurrentRunsCreateOneOrganizationOneDatabaseOneInvitationAndOneEmail()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        TaskCompletionSource releaseFirstSend = new(TaskCreationOptions.RunContinuationsAsynchronously);

        fixture.Emails.OnBeforeSendAsync = async (attempt, sendCancellationToken) =>
        {
            if (attempt == 1)
            {
                await releaseFirstSend.Task.WaitAsync(TimeSpan.FromSeconds(30), sendCancellationToken).ConfigureAwait(false);
            }
        };

        BootstrapResult[] results;

        try
        {
            results = await Task.WhenAll(
                BootstrapTestSupport.CreateRunner(worker, fixture, new BootstrapOptions { InstallerEmail = InstallerEmail }).RunAsync(cancellationToken),
                BootstrapTestSupport.CreateRunner(worker, fixture, new BootstrapOptions { InstallerEmail = InstallerEmail }).RunAsync(cancellationToken)).ConfigureAwait(true);
        }
        finally
        {
            _ = releaseFirstSend.TrySetResult();
            fixture.Emails.OnBeforeSendAsync = null;
        }

        Assert.All(results, result => Assert.True(result.Succeeded));
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "one e-mail is delivered").ConfigureAwait(true);
        await Eventually.HoldsAsync(
            async () => await PlatformData.OutgoingEnvelopesAsync(fixture, cancellationToken).ConfigureAwait(false) == 0
                && await fixture.CountRabbitMqMessagesAsync(MessagingHostingExtensions.InvitationEmailQueue).ConfigureAwait(false) == 0
                && await PlatformData.InFlightMessagesAsync(fixture, cancellationToken).ConfigureAwait(false) == 0,
            "all invitation delivery messages settle").ConfigureAwait(true);

        await AssertSingleSetupAsync(fixture, expectedEmails: 1, cancellationToken).ConfigureAwait(true);
        Assert.Equal(1, fixture.Emails.Attempts);
        Assert.Equal(1, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.InvitationSent, cancellationToken).ConfigureAwait(true));

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Invitation invitation = await platform.Invitations.SingleAsync(cancellationToken).ConfigureAwait(true);
            string token = TokenPattern().Match(fixture.Emails.Delivered[0].TextBody).Groups["token"].Value;

            _ = Assert.NotNull(invitation.SentAt);
            Assert.False(string.IsNullOrEmpty(token));
            Assert.True(TokenHasher.AreEqual(TokenHasher.Hash(token), invitation.TokenHash));
        }
    }

    [Fact]
    public async Task ExistingAdministratorIgnoresTheInstallerEmailAndCreatesNoInvitation()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        await BootstrapTestSupport.AddPlatformAdministratorAsync(fixture, cancellationToken).ConfigureAwait(true);

        BootstrapResult result = await BootstrapTestSupport.CreateRunner(worker, fixture, new BootstrapOptions { InstallerEmail = null })
            .RunAsync(cancellationToken).ConfigureAwait(true);

        Assert.True(result.Succeeded);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(1, await platform.Organizations.CountAsync(cancellationToken).ConfigureAwait(true));
            Assert.Equal(0, await platform.Invitations.CountAsync(cancellationToken).ConfigureAwait(true));
        }

        Assert.Empty(fixture.Emails.Delivered);
        Assert.Equal(0, await PlatformData.OutgoingEnvelopesAsync(fixture, cancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task ExpiredInstallerInvitationIsReplacedByANewOneForTheSameAddress()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        BootstrapRunner runner = BootstrapTestSupport.CreateRunner(worker, fixture, new BootstrapOptions { InstallerEmail = InstallerEmail });

        Assert.True((await runner.RunAsync(cancellationToken).ConfigureAwait(true)).Succeeded);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the first e-mail is delivered").ConfigureAwait(true);

        fixture.Time.Advance(TimeSpan.FromHours(25));

        Assert.True((await runner.RunAsync(cancellationToken).ConfigureAwait(true)).Succeeded);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 2, "the replacement e-mail is delivered").ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            List<Invitation> invitations = await platform.Invitations.OrderBy(invitation => invitation.CreatedAt).ToListAsync(cancellationToken).ConfigureAwait(true);

            Assert.Equal(2, invitations.Count);
            Assert.Equal(InvitationState.Expired, invitations[0].State);
            Assert.Equal(InvitationState.Pending, invitations[1].State);
            Assert.Equal(invitations[0].NormalizedEmail, invitations[1].NormalizedEmail);
            Assert.Equal(1, invitations.Count(invitation => invitation.State == InvitationState.Pending));
        }
    }

    [Fact]
    public async Task BrokenOrganizationDatabaseIsRecordedAndDoesNotStopTheOthers()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        Guid brokenId = Guid.CreateVersion7();
        string brokenName = OrganizationDatabaseName.For(brokenId);
        Guid healthyId = Guid.CreateVersion7();
        OrganizationDatabaseProvisioner provisioner = worker.Services.GetRequiredService<OrganizationDatabaseProvisioner>();
        string healthyName = (await provisioner.ProvisionAsync(healthyId, cancellationToken).ConfigureAwait(true)).DatabaseName;

        await Sql.ExecuteAsync(fixture.ServerConnectionString, $"CREATE DATABASE \"{brokenName}\" WITH ALLOW_CONNECTIONS false", cancellationToken).ConfigureAwait(true);

        try
        {
            await AddOrganizationAsync(fixture, brokenId, brokenName, cancellationToken).ConfigureAwait(true);
            await AddOrganizationAsync(fixture, healthyId, healthyName, cancellationToken).ConfigureAwait(true);

            BootstrapResult result = await BootstrapTestSupport.CreateRunner(worker, fixture, new BootstrapOptions { InstallerEmail = InstallerEmail }, organizations: new OrganizationOptions { AllowMultiple = true })
                .RunAsync(cancellationToken).ConfigureAwait(true);

            Assert.True(result.Succeeded);

            PlatformDbContext platform = PlatformData.Open(fixture);
            await using (platform.ConfigureAwait(true))
            {
                DatabaseLocation broken = await platform.DatabaseLocations.SingleAsync(location => location.OrganizationId == brokenId, cancellationToken).ConfigureAwait(true);
                DatabaseLocation healthy = await platform.DatabaseLocations.SingleAsync(location => location.OrganizationId == healthyId, cancellationToken).ConfigureAwait(true);

                Assert.False(string.IsNullOrEmpty(broken.LastFailure));
                Assert.Null(healthy.LastFailure);
                _ = Assert.NotNull(healthy.LastMigratedAt);
                Assert.True(await platform.Organizations.AnyAsync(organization => organization.IsInitial, cancellationToken).ConfigureAwait(true));
            }
        }
        finally
        {
            await Sql.ExecuteAsync(fixture.ServerConnectionString, $"DROP DATABASE IF EXISTS \"{brokenName}\" WITH (FORCE)", CancellationToken.None).ConfigureAwait(true);
            await fixture.DiscardWorkerAsync().ConfigureAwait(true);
            await fixture.ResetAsync().ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task ExistingOrganizationDatabasesReceiveTheNotesMigration()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        Guid organizationId = Guid.CreateVersion7();
        string databaseName = OrganizationDatabaseName.For(organizationId);
        OrganizationConnectionFactory connections = worker.Services.GetRequiredService<OrganizationConnectionFactory>();
        await PostgresDatabaseCreator.EnsureExistsAsync(connections.Maintenance, databaseName, cancellationToken).ConfigureAwait(true);
        NpgsqlConnectionStringBuilder organizationConnection = new(fixture.ServerConnectionString) { Database = databaseName };

        OrganizationDbContext organization = OrganizationData.Open(organizationConnection.ConnectionString);
        await using (organization.ConfigureAwait(true))
        {
            await organization.GetService<IMigrator>().MigrateAsync(InitialOrganizationMigration, cancellationToken).ConfigureAwait(true);
        }

        await AddOrganizationAsync(fixture, organizationId, databaseName, cancellationToken).ConfigureAwait(true);

        Assert.Equal(0, await Sql.ScalarAsync<long>(organizationConnection.ConnectionString, NotesTablesSql, cancellationToken).ConfigureAwait(true));

        BootstrapResult result = await BootstrapTestSupport.CreateRunner(worker, fixture, new BootstrapOptions { InstallerEmail = InstallerEmail }, organizations: new OrganizationOptions { AllowMultiple = true })
            .RunAsync(cancellationToken).ConfigureAwait(true);

        Assert.True(result.Succeeded);
        Assert.Equal(2, await Sql.ScalarAsync<long>(organizationConnection.ConnectionString, NotesTablesSql, cancellationToken).ConfigureAwait(true));

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            DatabaseLocation location = await platform.DatabaseLocations.SingleAsync(candidate => candidate.OrganizationId == organizationId, cancellationToken).ConfigureAwait(true);

            Assert.Equal(OrganizationSchema.CurrentVersion, location.SchemaVersion);
            Assert.Null(location.LastFailure);
        }
    }

    [Fact]
    public async Task ANeverProvisionedOrganizationIsQueuedAgainInsteadOfMigratedInline()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        SeededOrganization pending = await OrganizationSeed.SeedAsync(fixture, "Pending Co", "pending@example.test").ConfigureAwait(true);
        await BootstrapTestSupport.AddPlatformAdministratorAsync(fixture, cancellationToken).ConfigureAwait(true);

        BootstrapResult result = await BootstrapTestSupport.CreateRunner(worker, fixture, new BootstrapOptions(), organizations: new OrganizationOptions { AllowMultiple = true })
            .RunAsync(cancellationToken).ConfigureAwait(true);

        Assert.True(result.Succeeded);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the queued provisioning sends the invitation").ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            DatabaseLocation location = await platform.DatabaseLocations.SingleAsync(candidate => candidate.OrganizationId == pending.Organization.Id, cancellationToken).ConfigureAwait(true);

            _ = Assert.NotNull(location.LastMigratedAt);
            Assert.Equal(1, await platform.AuditEntries.CountAsync(entry => entry.Action == AuditActions.OrganizationDatabaseProvisioned && entry.OrganizationId == pending.Organization.Id, cancellationToken).ConfigureAwait(true));
        }

        Assert.Equal("pending@example.test", fixture.Emails.Delivered[0].RecipientAddress);
    }

    [Fact]
    public async Task ProvisioningTheSameOrganizationConcurrentlyCreatesOneDatabaseOneMigration()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        Guid organizationId = Guid.CreateVersion7();

        OrganizationDatabaseProvisioner provisioner = worker.Services.GetRequiredService<OrganizationDatabaseProvisioner>();
        ProvisionedDatabase[] provisioned = await Task.WhenAll(
            provisioner.ProvisionAsync(organizationId, cancellationToken),
            provisioner.ProvisionAsync(organizationId, cancellationToken)).ConfigureAwait(true);
        string[] names = [.. provisioned.Select(database => database.DatabaseName)];

        Assert.Equal(names[0], names[1]);

        NpgsqlConnectionStringBuilder organizationConnection = new(fixture.ServerConnectionString) { Database = names[0] };

        Assert.Equal(OrganizationData.MigrationCount(), await Sql.ScalarAsync<long>(organizationConnection.ConnectionString, MigrationHistorySql, cancellationToken).ConfigureAwait(true));
        Assert.Equal(1, await Sql.ScalarAsync<long>(fixture.ServerConnectionString, $"SELECT count(*) FROM pg_database WHERE datname = '{names[0]}'", cancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task OrganizationDatabaseCreatedWhileTheHostRunsHasItsOwnMessageStorage()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        Assert.True((await BootstrapTestSupport.CreateRunner(worker, fixture, new BootstrapOptions { InstallerEmail = InstallerEmail }).RunAsync(cancellationToken).ConfigureAwait(true)).Succeeded);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            DatabaseLocation location = await platform.DatabaseLocations.SingleAsync(cancellationToken).ConfigureAwait(true);
            NpgsqlConnectionStringBuilder organizationConnection = new(fixture.ServerConnectionString) { Database = location.DatabaseName };

            await Eventually.HoldsAsync(
                async () => await Sql.ScalarAsync<long>(organizationConnection.ConnectionString, OrganizationOutboxTableSql, cancellationToken).ConfigureAwait(false) == 2,
                "Wolverine creates the inbox and outbox tables in the organization database").ConfigureAwait(true);
        }

        Assert.True(await Sql.ScalarAsync<long>(fixture.ServerConnectionString, OrganizationDatabasesSql, cancellationToken).ConfigureAwait(true) >= 1);
    }

    [GeneratedRegex("token=(?<token>[A-Za-z0-9_-]+)", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TokenPattern();

    private static async Task AddOrganizationAsync(IntegrationFixture fixture, Guid organizationId, string databaseName, CancellationToken cancellationToken)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.Organizations.Add(new Organization { Id = organizationId, Status = OrganizationStatus.Active, CreatedAt = fixture.Time.GetUtcNow() });
            _ = platform.DatabaseLocations.Add(new DatabaseLocation { OrganizationId = organizationId, DatabaseName = databaseName, SchemaVersion = "stale", LastMigratedAt = fixture.Time.GetUtcNow() });
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task AssertSingleSetupAsync(IntegrationFixture fixture, int expectedEmails, CancellationToken cancellationToken)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            Assert.Equal(1, await platform.Organizations.CountAsync(cancellationToken).ConfigureAwait(false));
            Assert.Equal(1, await platform.DatabaseLocations.CountAsync(cancellationToken).ConfigureAwait(false));
            Assert.Equal(1, await platform.Invitations.CountAsync(cancellationToken).ConfigureAwait(false));
            Assert.Equal(1, await platform.InstallationSecrets.CountAsync(cancellationToken).ConfigureAwait(false));
            Assert.Equal(1, await platform.AuditEntries.CountAsync(entry => entry.Action == AuditActions.BootstrapCompleted, cancellationToken).ConfigureAwait(false));
            Assert.Equal(1, await platform.AuditEntries.CountAsync(entry => entry.Action == AuditActions.InvitationPrepared, cancellationToken).ConfigureAwait(false));
        }

        Assert.Equal(expectedEmails, fixture.Emails.Delivered.Count);
        PlatformDbContext locations = PlatformData.Open(fixture);
        await using (locations.ConfigureAwait(false))
        {
            string databaseName = await locations.DatabaseLocations.Select(location => location.DatabaseName).SingleAsync(cancellationToken).ConfigureAwait(false);

            Assert.Equal(1, await Sql.ScalarAsync<long>(fixture.ServerConnectionString, $"SELECT count(*) FROM pg_database WHERE datname = '{databaseName}'", cancellationToken).ConfigureAwait(false));
        }
    }
}