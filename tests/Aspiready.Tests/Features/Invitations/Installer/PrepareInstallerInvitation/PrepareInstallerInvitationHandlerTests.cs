using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Invitations.Installer.PrepareInstallerInvitation;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

using FluentValidation;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

using Wolverine;

namespace Aspiready.Tests.Features.Invitations.Installer.PrepareInstallerInvitation;

[Trait("Category", "Integration")]
public sealed class PrepareInstallerInvitationHandlerTests : IAsyncLifetime
{
    private const string InstallerEmail = "installer@example.test";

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
    public async Task RejectionDecidedFirstWritesNoRowsAndNoOutboxMessage()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);

        PrepareInstallerInvitationResult result = await InvokeAsync(new PrepareInstallerInvitationCommand(InstallerEmail, "en")).ConfigureAwait(true);

        Assert.Equal(PrepareInstallerInvitationOutcome.InitialOrganizationMissing, result.Outcome);
        await AssertNothingWrittenAsync(fixture, cancellationToken).ConfigureAwait(true);
    }

    [Fact]
    public async Task AdministratorExistingWritesNoRowsAndNoOutboxMessage()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        await BootstrapTestSupport.AddPlatformAdministratorAsync(fixture, cancellationToken).ConfigureAwait(true);

        PrepareInstallerInvitationResult result = await InvokeAsync(new PrepareInstallerInvitationCommand(InstallerEmail, "en")).ConfigureAwait(true);

        Assert.Equal(PrepareInstallerInvitationOutcome.AdministratorExists, result.Outcome);
        await AssertNothingWrittenAsync(fixture, cancellationToken, expectedAudit: 0).ConfigureAwait(true);
    }

    [Theory]
    [InlineData("not-an-address", "en")]
    [InlineData("", "en")]
    [InlineData(InstallerEmail, "fr")]
    public async Task InvalidCommandIsRejectedByFluentValidationBeforeTheHandlerRuns(string email, string language)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        _ = await BootstrapTestSupport.SeedPendingInvitationAsync(fixture, "seed@example.test", "en", cancellationToken).ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            _ = await platform.Invitations.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(true);
        }

        _ = await Assert.ThrowsAsync<ValidationException>(() => InvokeAsync(new PrepareInstallerInvitationCommand(email, language))).ConfigureAwait(true);

        await AssertNothingWrittenAsync(fixture, cancellationToken).ConfigureAwait(true);
    }

    [Fact]
    public async Task SuccessWritesTheInvitationTheAuditEntryAndExactlyOneEmailMessage()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        _ = await SeedInitialOrganizationAsync(fixture, cancellationToken).ConfigureAwait(true);

        PrepareInstallerInvitationResult result = await InvokeAsync(new PrepareInstallerInvitationCommand(InstallerEmail, "es")).ConfigureAwait(true);

        Assert.Equal(PrepareInstallerInvitationOutcome.Prepared, result.Outcome);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the cascaded e-mail is delivered once").ConfigureAwait(true);

        Invitation invitation = await BootstrapTestSupport.ReadInvitationAsync(fixture, result.InvitationId!.Value, cancellationToken).ConfigureAwait(true);

        Assert.Equal("es", invitation.Language);
        Assert.Equal(InvitationState.Pending, invitation.State);
        Assert.Equal(1, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.InvitationPrepared, cancellationToken).ConfigureAwait(true));
        Assert.Equal(1, fixture.Emails.Attempts);
    }

    [Fact]
    public async Task ValidPendingInvitationIsKeptAndNothingNewIsWritten()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        _ = await SeedInitialOrganizationAsync(fixture, cancellationToken).ConfigureAwait(true);

        PrepareInstallerInvitationResult first = await InvokeAsync(new PrepareInstallerInvitationCommand(InstallerEmail, "en")).ConfigureAwait(true);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the first e-mail is delivered").ConfigureAwait(true);
        await Eventually.HoldsAsync(async () => (await BootstrapTestSupport.ReadInvitationAsync(fixture, first.InvitationId!.Value, cancellationToken).ConfigureAwait(false)).SentAt is not null, "the send is committed").ConfigureAwait(true);
        PrepareInstallerInvitationResult second = await InvokeAsync(new PrepareInstallerInvitationCommand(InstallerEmail, "en")).ConfigureAwait(true);

        Assert.Equal(PrepareInstallerInvitationOutcome.AlreadyPending, second.Outcome);
        Assert.Equal(first.InvitationId, second.InvitationId);
        Assert.Equal(1, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.InvitationPrepared, cancellationToken).ConfigureAwait(true));
        _ = Assert.Single(fixture.Emails.Delivered);
        Assert.Equal(1, fixture.Emails.Attempts);
    }

    [Fact]
    public async Task ValidPendingInvitationThatWasNeverSentIsSentOnTheNextRun()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Invitation neverSent = await BootstrapTestSupport.SeedPendingInvitationAsync(fixture, InstallerEmail, "en", cancellationToken).ConfigureAwait(true);

        PrepareInstallerInvitationResult result = await InvokeAsync(new PrepareInstallerInvitationCommand(InstallerEmail, "en")).ConfigureAwait(true);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the e-mail of the never-sent invitation is delivered").ConfigureAwait(true);
        await Eventually.HoldsAsync(async () => (await BootstrapTestSupport.ReadInvitationAsync(fixture, neverSent.Id, cancellationToken).ConfigureAwait(false)).SentAt is not null, "the send is committed").ConfigureAwait(true);

        Assert.Equal(PrepareInstallerInvitationOutcome.AlreadyPending, result.Outcome);
        Assert.Equal(neverSent.Id, result.InvitationId);
        Assert.Equal(0, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.InvitationPrepared, cancellationToken).ConfigureAwait(true));
        Assert.Equal(1, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.InvitationSent, cancellationToken).ConfigureAwait(true));
    }

    private static async Task<Guid> SeedInitialOrganizationAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        Invitation seed = await BootstrapTestSupport.SeedPendingInvitationAsync(fixture, "seed@example.test", "en", cancellationToken).ConfigureAwait(false);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = await platform.Invitations.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        }

        return seed.OrganizationId;
    }

    private static async Task<PrepareInstallerInvitationResult> InvokeAsync(PrepareInstallerInvitationCommand command)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(false);

        return await worker.MessageBus().InvokeAsync<PrepareInstallerInvitationResult>(command, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task AssertNothingWrittenAsync(IntegrationFixture fixture, CancellationToken cancellationToken, int expectedAudit = 0)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            Assert.Equal(0, await platform.Invitations.CountAsync(cancellationToken).ConfigureAwait(false));
        }

        Assert.Equal(expectedAudit, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, action: null, cancellationToken).ConfigureAwait(false));
        Assert.Equal(0, await PlatformData.OutgoingEnvelopesAsync(fixture, cancellationToken).ConfigureAwait(false));
        Assert.Equal(0, await PlatformData.IncomingEnvelopesAsync(fixture, cancellationToken).ConfigureAwait(false));
        Assert.Empty(fixture.Emails.Delivered);
    }
}