using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Wolverine;

namespace Aspiready.Core.Features.Invitations.Delivery.SendInvitationEmail;

public static partial class SendInvitationEmailHandler
{
    private const string TemplateName = "InvitationEmail";

    public static async Task<Invitation?> LoadAsync(SendInvitationEmailCommand command, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);

        return await platform.Invitations
            .SingleOrDefaultAsync(invitation => invitation.Id == command.InvitationId, cancellationToken)
            .ConfigureAwait(false);
    }

    public static HandlerContinuation Validate(Invitation? invitation, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        bool isDeliverable = invitation is { State: InvitationState.Pending, SentAt: null }
            && invitation.ExpiresAt > timeProvider.GetUtcNow();

        return isDeliverable ? HandlerContinuation.Continue : HandlerContinuation.Stop;
    }

    public static async Task HandleAsync(
        SendInvitationEmailCommand command,
        Invitation invitation,
        PlatformDbContext platform,
        InvitationEmailComposer composer,
        IEmailSender sender,
        TimeProvider timeProvider,
        IOptions<InvitationOptions> options,
        ILogger<SendInvitationEmailCommand> logger,
        Envelope envelope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(invitation);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(composer);
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(envelope);

        string token = InvitationToken.Generate();
        int validityHours = (int)options.Value.InstallerValidity.TotalHours;
        EmailContent content = composer.Compose(invitation.Email, invitation.Language, token, validityHours);

        LogSending(logger, invitation.Id, TemplateName, invitation.Language, envelope.Attempts);

        await sender.SendAsync(content, cancellationToken).ConfigureAwait(false);

        DateTimeOffset now = timeProvider.GetUtcNow();

        invitation.TokenHash = TokenHasher.Hash(token);
        invitation.SentAt = now;

        _ = platform.AuditEntries.Add(new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            Action = AuditActions.InvitationSent,
            OrganizationId = invitation.OrganizationId,
            SubjectId = invitation.Id,
        });

        LogSent(logger, invitation.Id, TemplateName, invitation.Language);
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Sending invitation {InvitationId} with template {Template} in {Language}, attempt {Attempt}.")]
    private static partial void LogSending(ILogger logger, Guid invitationId, string template, string language, int attempt);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Sent invitation {InvitationId} with template {Template} in {Language}.")]
    private static partial void LogSent(ILogger logger, Guid invitationId, string template, string language);
}