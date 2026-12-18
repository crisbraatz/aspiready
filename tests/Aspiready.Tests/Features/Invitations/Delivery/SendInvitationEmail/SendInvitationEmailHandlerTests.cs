using System.Text.RegularExpressions;

using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Invitations.Delivery.SendInvitationEmail;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;
using Aspiready.Worker.Hosting;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

using Wolverine;

namespace Aspiready.Tests.Features.Invitations.Delivery.SendInvitationEmail;

[Trait("Category", "Integration")]
public sealed partial class SendInvitationEmailHandlerTests : IAsyncLifetime
{
    private const string DeadLetterQueue = "wolverine-dead-letter-queue";

    private const string Recipient = "recipient@example.test";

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
    public async Task MissingInvitationStopsWithoutWritingOrSending()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);

        await InvokeAsync(new SendInvitationEmailCommand(Guid.CreateVersion7())).ConfigureAwait(true);

        await AssertNothingChangedAsync(fixture, cancellationToken).ConfigureAwait(true);
    }

    [Fact]
    public async Task ExpiredInvitationStopsWithoutWritingOrSending()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Invitation invitation = await BootstrapTestSupport.SeedPendingInvitationAsync(fixture, Recipient, "en", cancellationToken).ConfigureAwait(true);

        fixture.Time.Advance(TimeSpan.FromHours(25));
        await InvokeAsync(new SendInvitationEmailCommand(invitation.Id)).ConfigureAwait(true);

        await AssertNothingChangedAsync(fixture, cancellationToken).ConfigureAwait(true);
        Assert.Null((await BootstrapTestSupport.ReadInvitationAsync(fixture, invitation.Id, cancellationToken).ConfigureAwait(true)).TokenHash);
    }

    [Fact]
    public async Task RevokedInvitationStopsWithoutWritingOrSending()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Invitation invitation = await BootstrapTestSupport.SeedPendingInvitationAsync(fixture, Recipient, "en", cancellationToken).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Invitation stored = await platform.Invitations.SingleAsync(candidate => candidate.Id == invitation.Id, cancellationToken).ConfigureAwait(true);
            stored.State = InvitationState.Revoked;
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(true);
        }

        await InvokeAsync(new SendInvitationEmailCommand(invitation.Id)).ConfigureAwait(true);

        await AssertNothingChangedAsync(fixture, cancellationToken).ConfigureAwait(true);
        Assert.Null((await BootstrapTestSupport.ReadInvitationAsync(fixture, invitation.Id, cancellationToken).ConfigureAwait(true)).TokenHash);
    }

    [Fact]
    public async Task AlreadySentInvitationStopsWithoutSendingAgain()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Invitation invitation = await BootstrapTestSupport.SeedPendingInvitationAsync(fixture, Recipient, "en", cancellationToken).ConfigureAwait(true);

        await InvokeAsync(new SendInvitationEmailCommand(invitation.Id)).ConfigureAwait(true);
        string firstHash = (await BootstrapTestSupport.ReadInvitationAsync(fixture, invitation.Id, cancellationToken).ConfigureAwait(true)).TokenHash!;
        await InvokeAsync(new SendInvitationEmailCommand(invitation.Id)).ConfigureAwait(true);

        _ = Assert.Single(fixture.Emails.Delivered);
        Assert.Equal(firstHash, (await BootstrapTestSupport.ReadInvitationAsync(fixture, invitation.Id, cancellationToken).ConfigureAwait(true)).TokenHash);
        Assert.Equal(1, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.InvitationSent, cancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task SenderExceptionRollsBackTheTokenHashTheAuditEntryAndTheOutbox()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Invitation invitation = await BootstrapTestSupport.SeedPendingInvitationAsync(fixture, Recipient, "en", cancellationToken).ConfigureAwait(true);
        fixture.Emails.FailureForAttempt = _ => new InvalidOperationException("The sender failed.");

        _ = await Assert.ThrowsAnyAsync<Exception>(() => InvokeAsync(new SendInvitationEmailCommand(invitation.Id))).ConfigureAwait(true);

        Invitation stored = await BootstrapTestSupport.ReadInvitationAsync(fixture, invitation.Id, cancellationToken).ConfigureAwait(true);

        Assert.Null(stored.TokenHash);
        Assert.Null(stored.SentAt);
        Assert.Equal(0, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, action: null, cancellationToken).ConfigureAwait(true));
        Assert.Equal(0, await PlatformData.OutgoingEnvelopesAsync(fixture, cancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task TransientFailuresAreRetriedDurablyUntilTheEmailIsDelivered()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        Invitation invitation = await BootstrapTestSupport.SeedPendingInvitationAsync(fixture, Recipient, "pt-BR", cancellationToken).ConfigureAwait(true);
        fixture.Emails.FailureForAttempt = attempt => attempt <= 2 ? new TransientEmailDeliveryException("The SMTP server is unavailable.") : null;

        await worker.MessageBus().PublishAsync(new SendInvitationEmailCommand(invitation.Id)).ConfigureAwait(true);

        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the e-mail is delivered after two transient failures").ConfigureAwait(true);
        await Eventually.HoldsAsync(async () => (await BootstrapTestSupport.ReadInvitationAsync(fixture, invitation.Id, cancellationToken).ConfigureAwait(false)).SentAt is not null, "the send is committed").ConfigureAwait(true);

        Invitation stored = await BootstrapTestSupport.ReadInvitationAsync(fixture, invitation.Id, cancellationToken).ConfigureAwait(true);
        string token = TokenPattern().Match(fixture.Emails.Delivered[0].TextBody).Groups["token"].Value;

        Assert.Equal(3, fixture.Emails.Attempts);
        Assert.Equal(InvitationState.Pending, stored.State);
        Assert.True(stored.ExpiresAt > fixture.Time.GetUtcNow());
        Assert.False(string.IsNullOrEmpty(token), fixture.Emails.Delivered[0].TextBody);
        Assert.True(TokenHasher.AreEqual(TokenHasher.Hash(token), stored.TokenHash));
        Assert.Contains("/pt-BR/invitation#token=", fixture.Emails.Delivered[0].TextBody, StringComparison.Ordinal);
        Assert.Equal(1, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.InvitationSent, cancellationToken).ConfigureAwait(true));
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(Recipient, StringComparison.OrdinalIgnoreCase) || message.Contains(token, StringComparison.Ordinal));
    }

    [Fact]
    public async Task PermanentFailureMovesTheMessageToTheDeadLetterQueueWithoutLoggingTheAddress()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        Invitation invitation = await BootstrapTestSupport.SeedPendingInvitationAsync(fixture, Recipient, "en", cancellationToken).ConfigureAwait(true);
        fixture.Emails.FailureForAttempt = _ => new PermanentEmailDeliveryException("SMTP delivery failed permanently with status 550.");

        await worker.MessageBus().PublishAsync(new SendInvitationEmailCommand(invitation.Id)).ConfigureAwait(true);

        await Eventually.HoldsAsync(async () => await fixture.CountRabbitMqMessagesAsync(DeadLetterQueue).ConfigureAwait(false) == 1, "the message is dead-lettered").ConfigureAwait(true);

        Assert.Equal(1, fixture.Emails.Attempts);
        Assert.Empty(fixture.Emails.Delivered);
        Assert.Null((await BootstrapTestSupport.ReadInvitationAsync(fixture, invitation.Id, cancellationToken).ConfigureAwait(true)).TokenHash);
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(Recipient, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task AConcurrentChangeToTheInvitationIsRetriedOnceWithFreshData()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        Invitation invitation = await BootstrapTestSupport.SeedPendingInvitationAsync(fixture, Recipient, "en", cancellationToken).ConfigureAwait(true);
        long deadLettersBefore = await fixture.CountRabbitMqMessagesAsync(DeadLetterQueue).ConfigureAwait(true);
        fixture.Emails.FailureForAttempt = attempt =>
        {
            if (attempt == 1)
            {
                ChangeLanguage(fixture, invitation.Id, "es");
            }

            return null;
        };

        await worker.MessageBus().PublishAsync(new SendInvitationEmailCommand(invitation.Id)).ConfigureAwait(true);

        await Eventually.HoldsAsync(async () => await PlatformData.ScheduledIncomingEnvelopesAsync(fixture, cancellationToken).ConfigureAwait(false) == 1, "the retry is scheduled after the concurrency conflict").ConfigureAwait(true);

        fixture.Time.Advance(TimeSpan.FromSeconds(2));

        await Eventually.HoldsAsync(async () => (await BootstrapTestSupport.ReadInvitationAsync(fixture, invitation.Id, cancellationToken).ConfigureAwait(false)).SentAt is not null, "the send is committed after the retry").ConfigureAwait(true);

        Invitation stored = await BootstrapTestSupport.ReadInvitationAsync(fixture, invitation.Id, cancellationToken).ConfigureAwait(true);

        Assert.Equal(2, fixture.Emails.Attempts);
        Assert.Equal("es", stored.Language);
        Assert.Contains("/es/invitation#token=", fixture.Emails.Delivered[^1].TextBody, StringComparison.Ordinal);
        Assert.Equal(1, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.InvitationSent, cancellationToken).ConfigureAwait(true));
        Assert.Equal(deadLettersBefore, await fixture.CountRabbitMqMessagesAsync(DeadLetterQueue).ConfigureAwait(true));
    }

    [Fact]
    public async Task OrganizationInvitationUsesTheOrganizationValidityAndNamesTheOrganization()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme & Sons", Recipient, "es").ConfigureAwait(true);
        await fixture.DiscardWorkerAsync().ConfigureAwait(true);
        Dictionary<string, string?> settings = new(StringComparer.Ordinal) { ["Invitations:OrganizationValidity"] = "2.00:00:00" };
        HostApplicationBuilder builder = WorkerHostFactory.CreateBuilder(fixture, settings);
        _ = builder.AddWorkerServices(listenForMessages: false);
        _ = builder.Services.RunWolverineInSoloMode();

        using IHost host = builder.Build();
        await host.StartAsync(cancellationToken).ConfigureAwait(true);

        try
        {
            await host.MessageBus().InvokeAsync(new SendInvitationEmailCommand(seeded.Invitation.Id), cancellationToken).ConfigureAwait(true);
        }
        finally
        {
            await host.StopAsync(CancellationToken.None).ConfigureAwait(true);
        }

        EmailContent delivered = Assert.Single(fixture.Emails.Delivered);
        Invitation stored = await BootstrapTestSupport.ReadInvitationAsync(fixture, seeded.Invitation.Id, cancellationToken).ConfigureAwait(true);

        Assert.Contains("48", delivered.TextBody, StringComparison.Ordinal);
        Assert.Contains("Acme &amp; Sons", delivered.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("/es/invitation#token=", delivered.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Acme", delivered.Subject, StringComparison.Ordinal);
        _ = Assert.NotNull(stored.SentAt);
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains("Acme", StringComparison.Ordinal) || message.Contains(Recipient, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ConcurrentDeliveriesForTheSameInvitationSendExactlyOneEmail()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Invitation invitation = await BootstrapTestSupport.SeedPendingInvitationAsync(fixture, Recipient, "en", cancellationToken).ConfigureAwait(true);
        TaskCompletionSource firstEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource secondEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseSend = new(TaskCreationOptions.RunContinuationsAsynchronously);

        fixture.Emails.OnBeforeSendAsync = async (attempt, sendCancellationToken) =>
        {
            if (attempt == 1)
            {
                _ = firstEntered.TrySetResult();
                await releaseSend.Task.WaitAsync(TimeSpan.FromSeconds(30), sendCancellationToken).ConfigureAwait(false);

                return;
            }

            _ = secondEntered.TrySetResult();
        };

        Task first;
        Task second;
        Task completed;

        try
        {
            first = InvokeAsync(new SendInvitationEmailCommand(invitation.Id));
            await firstEntered.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(true);

            second = InvokeAsync(new SendInvitationEmailCommand(invitation.Id));
            completed = await Task.WhenAny(secondEntered.Task, second, Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken)).ConfigureAwait(true);
        }
        finally
        {
            _ = releaseSend.TrySetResult();
            fixture.Emails.OnBeforeSendAsync = null;
        }

        await Task.WhenAll(first, second).ConfigureAwait(true);

        Assert.False(secondEntered.Task.IsCompleted);
        Assert.NotSame(second, completed);
        Assert.Equal(1, fixture.Emails.Attempts);

        await AssertSingleDeliveredEmailMatchesStoredInvitationAsync(fixture, invitation.Id, cancellationToken).ConfigureAwait(true);
    }

    [Fact]
    public async Task ConcurrentDeliveriesForDifferentInvitationsRunInParallel()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        (Invitation firstInvitation, Invitation secondInvitation) = await SeedTwoPendingMemberInvitationsAsync(fixture, cancellationToken).ConfigureAwait(true);
        int entered = 0;
        TaskCompletionSource bothEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);

        fixture.Emails.OnBeforeSendAsync = async (attempt, sendCancellationToken) =>
        {
            _ = attempt;

            if (Interlocked.Increment(ref entered) == 2)
            {
                _ = bothEntered.TrySetResult();
            }

            await bothEntered.Task.WaitAsync(TimeSpan.FromSeconds(15), sendCancellationToken).ConfigureAwait(false);
        };

        try
        {
            await Task.WhenAll(
                InvokeAsync(new SendInvitationEmailCommand(firstInvitation.Id)),
                InvokeAsync(new SendInvitationEmailCommand(secondInvitation.Id))).ConfigureAwait(true);
        }
        finally
        {
            _ = bothEntered.TrySetResult();
            fixture.Emails.OnBeforeSendAsync = null;
        }

        Assert.True(bothEntered.Task.IsCompletedSuccessfully);
        Assert.Equal(2, fixture.Emails.Attempts);
        Assert.Equal(2, fixture.Emails.Delivered.Count);
        Assert.Equal(2, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.InvitationSent, cancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task DuplicatePublishedCommandsForTheSameInvitationSendExactlyOneEmail()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        Invitation invitation = await BootstrapTestSupport.SeedPendingInvitationAsync(fixture, Recipient, "en", cancellationToken).ConfigureAwait(true);
        TaskCompletionSource firstEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseSend = new(TaskCreationOptions.RunContinuationsAsynchronously);

        fixture.Emails.OnBeforeSendAsync = async (attempt, sendCancellationToken) =>
        {
            if (attempt == 1)
            {
                _ = firstEntered.TrySetResult();
                await releaseSend.Task.WaitAsync(TimeSpan.FromSeconds(30), sendCancellationToken).ConfigureAwait(false);
            }
        };

        try
        {
            await worker.MessageBus().PublishAsync(new SendInvitationEmailCommand(invitation.Id)).ConfigureAwait(true);
            await firstEntered.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(true);
            await worker.MessageBus().PublishAsync(new SendInvitationEmailCommand(invitation.Id)).ConfigureAwait(true);

            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(true);
        }
        finally
        {
            _ = releaseSend.TrySetResult();
            fixture.Emails.OnBeforeSendAsync = null;
        }

        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "one e-mail is delivered").ConfigureAwait(true);
        await Eventually.HoldsAsync(
            async () => (await BootstrapTestSupport.ReadInvitationAsync(fixture, invitation.Id, cancellationToken).ConfigureAwait(false)).SentAt is not null
                && await PlatformData.OutgoingEnvelopesAsync(fixture, cancellationToken).ConfigureAwait(false) == 0
                && await fixture.CountRabbitMqMessagesAsync(MessagingHostingExtensions.InvitationEmailQueue).ConfigureAwait(false) == 0
                && await PlatformData.InFlightMessagesAsync(fixture, cancellationToken).ConfigureAwait(false) == 0,
            "all duplicate commands settle").ConfigureAwait(true);

        Assert.Equal(1, fixture.Emails.Attempts);
        await AssertSingleDeliveredEmailMatchesStoredInvitationAsync(fixture, invitation.Id, cancellationToken).ConfigureAwait(true);
        Assert.Equal(0, await fixture.CountRabbitMqMessagesAsync(DeadLetterQueue).ConfigureAwait(true));
    }

    [GeneratedRegex("token=(?<token>[A-Za-z0-9_-]+)", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TokenPattern();

    private static async Task<(Invitation First, Invitation Second)> SeedTwoPendingMemberInvitationsAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        DateTimeOffset now = fixture.Time.GetUtcNow();
        Organization organization = new()
        {
            Id = Guid.CreateVersion7(now),
            Name = "Parallel Co",
            Status = OrganizationStatus.Active,
            CreatedAt = now,
        };
        Invitation first = CreateMemberInvitation(organization.Id, "first@example.test", now);
        Invitation second = CreateMemberInvitation(organization.Id, "second@example.test", now);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.Organizations.Add(organization);
            platform.Invitations.AddRange(first, second);
            _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return (first, second);
    }

    private static Invitation CreateMemberInvitation(Guid organizationId, string email, DateTimeOffset now)
    {
        return new Invitation
        {
            Id = Guid.CreateVersion7(now),
            Kind = InvitationKind.Member,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            OrganizationId = organizationId,
            GrantsPlatformAdministrator = false,
            OrganizationRole = MembershipRole.Member,
            State = InvitationState.Pending,
            Language = "en",
            CreatedAt = now,
            ExpiresAt = now.AddDays(7),
        };
    }

    private static void ChangeLanguage(IntegrationFixture fixture, Guid invitationId, string language)
    {
        using PlatformDbContext platform = PlatformData.Open(fixture);

        _ = platform.Invitations
            .Where(invitation => invitation.Id == invitationId)
            .ExecuteUpdate(setters => setters.SetProperty(invitation => invitation.Language, language));
    }

    private static async Task InvokeAsync(SendInvitationEmailCommand command)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(false);

        await worker.MessageBus().InvokeAsync(command, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task AssertSingleDeliveredEmailMatchesStoredInvitationAsync(IntegrationFixture fixture, Guid invitationId, CancellationToken cancellationToken)
    {
        EmailContent delivered = Assert.Single(fixture.Emails.Delivered);
        Invitation stored = await BootstrapTestSupport.ReadInvitationAsync(fixture, invitationId, cancellationToken).ConfigureAwait(false);
        string token = TokenPattern().Match(delivered.TextBody).Groups["token"].Value;

        _ = Assert.NotNull(stored.SentAt);
        Assert.False(string.IsNullOrEmpty(token));
        Assert.True(TokenHasher.AreEqual(TokenHasher.Hash(token), stored.TokenHash));
        Assert.Equal(1, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.InvitationSent, cancellationToken).ConfigureAwait(false));
    }

    private static async Task AssertNothingChangedAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        Assert.Empty(fixture.Emails.Delivered);
        Assert.Equal(0, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, action: null, cancellationToken).ConfigureAwait(false));
        Assert.Equal(0, await PlatformData.OutgoingEnvelopesAsync(fixture, cancellationToken).ConfigureAwait(false));
    }
}