using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Wolverine;

namespace Aspiready.Core.Features.Platform.Accounts.Notifications.SendAccountAdministrationNotificationEmail;

public static partial class SendAccountAdministrationNotificationEmailHandler
{
    private const string TemplateName = "AccountAdministrationNotificationEmail";

    public static async Task<AccountAdministrationNotificationRecipient?> LoadAsync(
        SendAccountAdministrationNotificationEmailCommand command,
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

        return account?.Email is null
            ? null
            : new AccountAdministrationNotificationRecipient(account.Id, account.Email, account.Name, AccountEmailLanguage.Choose(localization.Value, account));
    }

    public static HandlerContinuation Validate(AccountAdministrationNotificationRecipient? recipient)
    {
        return recipient is null ? HandlerContinuation.Stop : HandlerContinuation.Continue;
    }

    public static async Task HandleAsync(
        SendAccountAdministrationNotificationEmailCommand command,
        AccountAdministrationNotificationRecipient recipient,
        AccountAdministrationNotificationEmailComposer composer,
        IEmailSender sender,
        ILogger<SendAccountAdministrationNotificationEmailCommand> logger,
        Envelope envelope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(recipient);
        ArgumentNullException.ThrowIfNull(composer);
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(envelope);

        EmailContent content = composer.Compose(recipient.Address, recipient.Name, recipient.Language, command.Kind, command.OccurredAt);

        LogSending(logger, recipient.AccountId, command.Kind, TemplateName, recipient.Language, envelope.Attempts);

        await sender.SendAsync(content, cancellationToken).ConfigureAwait(false);

        LogSent(logger, recipient.AccountId, command.Kind, TemplateName, recipient.Language);
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Sending account administration notification {Kind} to account {AccountId} with template {Template} in {Language}, attempt {Attempt}.")]
    private static partial void LogSending(ILogger logger, Guid accountId, AccountAdministrationNotificationKind kind, string template, string language, int attempt);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Sent account administration notification {Kind} to account {AccountId} with template {Template} in {Language}.")]
    private static partial void LogSent(ILogger logger, Guid accountId, AccountAdministrationNotificationKind kind, string template, string language);
}