using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Platform.Support;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Wolverine;

namespace Aspiready.Core.Features.Accounts.Deletion.SendAccountDeletedEmail;

public static partial class SendAccountDeletedEmailHandler
{
    private const string TemplateName = "AccountDeletedEmail";

    public static async Task HandleAsync(
        SendAccountDeletedEmailCommand command,
        IEmailSender sender,
        IOptions<LocalizationOptions> localization,
        IOptions<SupportOptions> support,
        ILogger<SendAccountDeletedEmailCommand> logger,
        Envelope envelope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(support);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(envelope);

        string language = AccountEmailLanguage.Choose(localization.Value, command.Language);
        EmailContent content = AccountDeletedEmailComposer.Compose(command.Address, language, command.OccurredAt, support.Value);

        LogSending(logger, command.AccountId, TemplateName, language, envelope.Attempts);

        await sender.SendAsync(content, cancellationToken).ConfigureAwait(false);

        LogSent(logger, command.AccountId, TemplateName, language);
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Sending account deleted confirmation for account {AccountId} with template {Template} in {Language}, attempt {Attempt}.")]
    private static partial void LogSending(ILogger logger, Guid accountId, string template, string language, int attempt);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Sent account deleted confirmation for account {AccountId} with template {Template} in {Language}.")]
    private static partial void LogSent(ILogger logger, Guid accountId, string template, string language);
}