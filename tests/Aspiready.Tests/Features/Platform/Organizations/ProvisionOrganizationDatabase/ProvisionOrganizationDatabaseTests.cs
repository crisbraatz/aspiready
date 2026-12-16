using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Platform.Organizations.ProvisionOrganizationDatabase;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Npgsql;

using Wolverine;

namespace Aspiready.Tests.Features.Platform.Organizations.ProvisionOrganizationDatabase;

[Trait("Category", "Integration")]
public sealed class ProvisionOrganizationDatabaseTests : IAsyncLifetime
{
    private const string Responsible = "responsible@example.test";

    private const string MigrationHistorySql = "SELECT count(*) FROM public.\"__EFMigrationsHistory\"";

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
    public async Task ProvisioningCreatesAndMigratesTheDatabaseRecordsItRestampsTheExpiryAndSendsTheInvitation()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme <b>Learning</b>", Responsible, "pt-BR").ConfigureAwait(true);

        fixture.Time.Advance(TimeSpan.FromHours(3));
        await worker.MessageBus().InvokeAsync(new ProvisionOrganizationDatabaseCommand(seeded.Organization.Id), cancellationToken).ConfigureAwait(true);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the invitation e-mail is delivered after provisioning").ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            DatabaseLocation location = await platform.DatabaseLocations.SingleAsync(cancellationToken).ConfigureAwait(true);
            Invitation invitation = await platform.Invitations.SingleAsync(cancellationToken).ConfigureAwait(true);
            AuditEntry[] audit = await platform.AuditEntries.Where(entry => entry.Action == AuditActions.OrganizationDatabaseProvisioned).ToArrayAsync(cancellationToken).ConfigureAwait(true);

            Assert.False(string.IsNullOrEmpty(location.SchemaVersion));
            Assert.Equal(fixture.Time.GetUtcNow(), location.LastMigratedAt);
            Assert.Null(location.LastFailure);
            Assert.Equal(fixture.Time.GetUtcNow().AddHours(24), invitation.ExpiresAt);
            _ = Assert.NotNull(invitation.SentAt);
            Assert.False(string.IsNullOrEmpty(invitation.TokenHash));

            AuditEntry entry = Assert.Single(audit);

            Assert.Equal(seeded.Organization.Id, entry.OrganizationId);
            Assert.Null(entry.ActorAccountId);

            NpgsqlConnectionStringBuilder organizationConnection = new(fixture.ServerConnectionString) { Database = location.DatabaseName };

            Assert.Equal(OrganizationData.MigrationCount(), await Sql.ScalarAsync<long>(organizationConnection.ConnectionString, MigrationHistorySql, cancellationToken).ConfigureAwait(true));
        }

        Assert.Equal(Responsible, fixture.Emails.Delivered[0].RecipientAddress);
        Assert.Contains("/pt-BR/invitation#token=", fixture.Emails.Delivered[0].TextBody, StringComparison.Ordinal);
        Assert.Contains("Acme &lt;b&gt;Learning&lt;/b&gt;", fixture.Emails.Delivered[0].HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>Learning</b>", fixture.Emails.Delivered[0].HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Acme", fixture.Emails.Delivered[0].Subject, StringComparison.Ordinal);
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(Responsible, StringComparison.OrdinalIgnoreCase) || message.Contains("Acme", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RunningAgainChangesNothingAndSendsNothingMore()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible).ConfigureAwait(true);

        await worker.MessageBus().InvokeAsync(new ProvisionOrganizationDatabaseCommand(seeded.Organization.Id), cancellationToken).ConfigureAwait(true);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the invitation e-mail is delivered").ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromHours(1));
        await worker.MessageBus().InvokeAsync(new ProvisionOrganizationDatabaseCommand(seeded.Organization.Id), cancellationToken).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            DatabaseLocation location = await platform.DatabaseLocations.SingleAsync(cancellationToken).ConfigureAwait(true);

            Assert.Equal(fixture.Time.GetUtcNow().AddHours(-1), location.LastMigratedAt);
            Assert.Equal(1, await platform.AuditEntries.CountAsync(entry => entry.Action == AuditActions.OrganizationDatabaseProvisioned, cancellationToken).ConfigureAwait(true));
        }

        _ = Assert.Single(fixture.Emails.Delivered);
    }

    [Fact]
    public async Task ADatabaseThatExistsButWasNeverRecordedIsReusedAndRecordedOnce()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible).ConfigureAwait(true);
        OrganizationDatabaseProvisioner provisioner = worker.Services.GetRequiredService<OrganizationDatabaseProvisioner>();

        _ = await provisioner.ProvisionAsync(seeded.Organization.Id, cancellationToken).ConfigureAwait(true);
        await worker.MessageBus().InvokeAsync(new ProvisionOrganizationDatabaseCommand(seeded.Organization.Id), cancellationToken).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            _ = Assert.NotNull((await platform.DatabaseLocations.SingleAsync(cancellationToken).ConfigureAwait(true)).LastMigratedAt);
        }

        NpgsqlConnectionStringBuilder organizationConnection = new(fixture.ServerConnectionString) { Database = OrganizationDatabaseName.For(seeded.Organization.Id) };

        Assert.Equal(OrganizationData.MigrationCount(), await Sql.ScalarAsync<long>(organizationConnection.ConnectionString, MigrationHistorySql, cancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task ACancelledInvitationIsNotSentButTheDatabaseIsStillProvisioned()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", Responsible, state: InvitationState.Revoked).ConfigureAwait(true);

        await worker.MessageBus().InvokeAsync(new ProvisionOrganizationDatabaseCommand(seeded.Organization.Id), cancellationToken).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            _ = Assert.NotNull((await platform.DatabaseLocations.SingleAsync(cancellationToken).ConfigureAwait(true)).LastMigratedAt);
            Assert.Null((await platform.Invitations.SingleAsync(cancellationToken).ConfigureAwait(true)).SentAt);
        }

        Assert.Equal(0, await PlatformData.OutgoingEnvelopesAsync(fixture, cancellationToken).ConfigureAwait(true));
        Assert.Empty(fixture.Emails.Delivered);
    }

    [Fact]
    public async Task AnUnknownOrganizationStopsWithoutWritingAnything()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        await worker.MessageBus().InvokeAsync(new ProvisionOrganizationDatabaseCommand(Guid.CreateVersion7()), cancellationToken).ConfigureAwait(true);

        Assert.Equal(0, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, action: null, cancellationToken).ConfigureAwait(true));
        Assert.Equal(0, await PlatformData.OutgoingEnvelopesAsync(fixture, cancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task AFailingOrganizationDoesNotBlockTheOthersAndSendsNothingMeanwhile()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        SeededOrganization broken = await OrganizationSeed.SeedAsync(fixture, "Broken", "broken@example.test").ConfigureAwait(true);
        SeededOrganization healthy = await OrganizationSeed.SeedAsync(fixture, "Healthy", Responsible).ConfigureAwait(true);
        string brokenName = OrganizationDatabaseName.For(broken.Organization.Id);

        await Sql.ExecuteAsync(fixture.ServerConnectionString, $"CREATE DATABASE \"{brokenName}\" WITH ALLOW_CONNECTIONS false", cancellationToken).ConfigureAwait(true);

        try
        {
            IMessageBus bus = worker.MessageBus();

            await bus.PublishAsync(new ProvisionOrganizationDatabaseCommand(broken.Organization.Id)).ConfigureAwait(true);
            await bus.PublishAsync(new ProvisionOrganizationDatabaseCommand(healthy.Organization.Id)).ConfigureAwait(true);

            await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the healthy organization is provisioned and its invitation sent").ConfigureAwait(true);

            PlatformDbContext platform = PlatformData.Open(fixture);
            await using (platform.ConfigureAwait(true))
            {
                DatabaseLocation brokenLocation = await platform.DatabaseLocations.SingleAsync(location => location.OrganizationId == broken.Organization.Id, cancellationToken).ConfigureAwait(true);
                DatabaseLocation healthyLocation = await platform.DatabaseLocations.SingleAsync(location => location.OrganizationId == healthy.Organization.Id, cancellationToken).ConfigureAwait(true);

                Assert.Null(brokenLocation.LastMigratedAt);
                _ = Assert.NotNull(healthyLocation.LastMigratedAt);
                Assert.Equal(1, await platform.AuditEntries.CountAsync(entry => entry.Action == AuditActions.OrganizationDatabaseProvisioned, cancellationToken).ConfigureAwait(true));
            }

            Assert.Equal(Responsible, fixture.Emails.Delivered[0].RecipientAddress);
        }
        finally
        {
            await fixture.DiscardWorkerAsync().ConfigureAwait(true);
            await Sql.ExecuteAsync(fixture.ServerConnectionString, $"DROP DATABASE IF EXISTS \"{brokenName}\" WITH (FORCE)", CancellationToken.None).ConfigureAwait(true);
            await fixture.ResetAsync().ConfigureAwait(true);
        }
    }
}