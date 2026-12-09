using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Wolverine;

namespace Aspiready.Core.Features.Platform.Organizations.Notifications.SendOrganizationStatusNotificationEmail;

public static partial class SendOrganizationStatusNotificationEmailHandler
{
    private const string TemplateName = "OrganizationStatusNotificationEmail";

    public static async Task<OrganizationStatusNotificationRecipient?> LoadAsync(
        SendOrganizationStatusNotificationEmailCommand command,
        PlatformDbContext platform,
        IOptions<LocalizationOptions> localization,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(localization);

        Account? account = await platform.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == command.AccountId, cancellationToken)
            .ConfigureAwait(false);

        string? organizationName = await platform.Organizations
            .Where(organization => organization.Id == command.OrganizationId)
            .Select(organization => organization.Name)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return account?.Email is null || organizationName is null
            ? null
            : new OrganizationStatusNotificationRecipient(account.Id, account.Email, account.Name, AccountEmailLanguage.Choose(localization.Value, account), organizationName);
    }

    public static HandlerContinuation Validate(OrganizationStatusNotificationRecipient? recipient)
    {
        return recipient is null ? HandlerContinuation.Stop : HandlerContinuation.Continue;
    }

    public static async Task HandleAsync(
        SendOrganizationStatusNotificationEmailCommand command,
        OrganizationStatusNotificationRecipient recipient,
        OrganizationStatusNotificationEmailComposer composer,
        IEmailSender sender,
        ILogger<SendOrganizationStatusNotificationEmailCommand> logger,
        Envelope envelope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(recipient);
        ArgumentNullException.ThrowIfNull(composer);
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(envelope);

        EmailContent content = composer.Compose(recipient.Address, recipient.Name, recipient.Language, recipient.OrganizationName, command.Kind, command.OccurredAt);

        LogSending(logger, recipient.AccountId, command.OrganizationId, command.Kind, TemplateName, recipient.Language, envelope.Attempts);

        await sender.SendAsync(content, cancellationToken).ConfigureAwait(false);

        LogSent(logger, recipient.AccountId, command.OrganizationId, command.Kind, TemplateName, recipient.Language);
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Sending organization status notification {Kind} to account {AccountId} for organization {OrganizationId} with template {Template} in {Language}, attempt {Attempt}.")]
    private static partial void LogSending(ILogger logger, Guid accountId, Guid organizationId, OrganizationStatusNotificationKind kind, string template, string language, int attempt);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Sent organization status notification {Kind} to account {AccountId} for organization {OrganizationId} with template {Template} in {Language}.")]
    private static partial void LogSent(ILogger logger, Guid accountId, Guid organizationId, OrganizationStatusNotificationKind kind, string template, string language);
}