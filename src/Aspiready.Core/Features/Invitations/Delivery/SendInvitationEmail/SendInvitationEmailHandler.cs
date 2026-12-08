using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using JasperFx.Core;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace Aspiready.Core.Features.Invitations.Delivery.SendInvitationEmail;

public static partial class SendInvitationEmailHandler
{
    private const string InstallerTemplateName = "InvitationEmail";

    private const string OrganizationTemplateName = "OrganizationInvitationEmail";

    public static void Configure(HandlerChain chain)
    {
        ArgumentNullException.ThrowIfNull(chain);

        _ = chain.OnException<DbUpdateConcurrencyException>().ScheduleRetry(1.Seconds());
    }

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
        bool forOrganization = invitation.Kind == InvitationKind.Organization;
        string templateName = forOrganization ? OrganizationTemplateName : InstallerTemplateName;
        TimeSpan validity = forOrganization ? options.Value.OrganizationValidity : options.Value.InstallerValidity;
        EmailContent content = forOrganization
            ? composer.ComposeForOrganization(invitation.Email, invitation.Language, token, (int)validity.TotalHours, await ReadOrganizationNameAsync(invitation, platform, cancellationToken).ConfigureAwait(false))
            : composer.Compose(invitation.Email, invitation.Language, token, (int)validity.TotalHours);

        LogSending(logger, invitation.Id, templateName, invitation.Language, envelope.Attempts);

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

        LogSent(logger, invitation.Id, templateName, invitation.Language);
    }

    private static async Task<string> ReadOrganizationNameAsync(Invitation invitation, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        string? name = await platform.Organizations
            .Where(organization => organization.Id == invitation.OrganizationId)
            .Select(organization => organization.Name)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return name ?? throw new InvalidOperationException($"The organization of invitation {invitation.Id} has no name.");
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Sending invitation {InvitationId} with template {Template} in {Language}, attempt {Attempt}.")]
    private static partial void LogSending(ILogger logger, Guid invitationId, string template, string language, int attempt);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Sent invitation {InvitationId} with template {Template} in {Language}.")]
    private static partial void LogSent(ILogger logger, Guid invitationId, string template, string language);
}