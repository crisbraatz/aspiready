using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Wolverine;

namespace Aspiready.Core.Features.Accounts.Notifications.SendSecurityNotificationEmail;

public static partial class SendSecurityNotificationEmailHandler
{
    private const string TemplateName = "SecurityNotificationEmail";

    public static async Task<Account?> LoadAsync(SendSecurityNotificationEmailCommand command, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);

        return await platform.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(account => account.Id == command.AccountId, cancellationToken)
            .ConfigureAwait(false);
    }

    public static HandlerContinuation Validate(Account? account)
    {
        return account is { Email: not null } ? HandlerContinuation.Continue : HandlerContinuation.Stop;
    }

    public static async Task HandleAsync(
        SendSecurityNotificationEmailCommand command,
        Account account,
        SecurityNotificationEmailComposer composer,
        IEmailSender sender,
        IOptions<LocalizationOptions> localization,
        ILogger<SendSecurityNotificationEmailCommand> logger,
        Envelope envelope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(composer);
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(envelope);

        string language = ChooseLanguage(localization.Value, account);
        EmailContent content = composer.Compose(account.Email!, account.Name, language, command.Kind, command.OccurredAt);

        LogSending(logger, account.Id, command.Kind, TemplateName, language, envelope.Attempts);

        await sender.SendAsync(content, cancellationToken).ConfigureAwait(false);

        LogSent(logger, account.Id, command.Kind, TemplateName, language);
    }

    private static string ChooseLanguage(LocalizationOptions localization, Account account)
    {
        return string.Equals(localization.Mode, LocalizationMode.SingleLanguage, StringComparison.Ordinal)
            ? localization.Language
            : account.Language;
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Sending security notification {Kind} to account {AccountId} with template {Template} in {Language}, attempt {Attempt}.")]
    private static partial void LogSending(ILogger logger, Guid accountId, SecurityNotificationKind kind, string template, string language, int attempt);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Sent security notification {Kind} to account {AccountId} with template {Template} in {Language}.")]
    private static partial void LogSent(ILogger logger, Guid accountId, SecurityNotificationKind kind, string template, string language);
}