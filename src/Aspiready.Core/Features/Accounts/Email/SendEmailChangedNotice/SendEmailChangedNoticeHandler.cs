using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Platform.Support;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Wolverine;

namespace Aspiready.Core.Features.Accounts.Email.SendEmailChangedNotice;

public static partial class SendEmailChangedNoticeHandler
{
    private const string TemplateName = "EmailChangedNotice";

    public static async Task<EmailChangeDelivery?> LoadAsync(SendEmailChangedNoticeCommand command, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);

        AccountEmailChange? change = await platform.AccountEmailChanges
            .SingleOrDefaultAsync(candidate => candidate.Id == command.ChangeId, cancellationToken)
            .ConfigureAwait(false);

        Account? account = change is null
            ? null
            : await platform.Users.AsNoTracking().SingleOrDefaultAsync(candidate => candidate.Id == change.AccountId, cancellationToken).ConfigureAwait(false);

        return change is null || account is null ? null : new EmailChangeDelivery(change, account);
    }

    public static HandlerContinuation Validate(EmailChangeDelivery? delivery)
    {
        return delivery is { Change: { State: EmailChangeState.Confirmed, PreviousEmail: not null } } ? HandlerContinuation.Continue : HandlerContinuation.Stop;
    }

    public static async Task HandleAsync(
        SendEmailChangedNoticeCommand command,
        EmailChangeDelivery delivery,
        PlatformDbContext platform,
        IEmailSender sender,
        IOptions<LocalizationOptions> localization,
        IOptions<SupportOptions> support,
        ILogger<SendEmailChangedNoticeCommand> logger,
        Envelope envelope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(delivery);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(support);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(envelope);

        AccountEmailChange change = delivery.Change;
        string language = AccountEmailLanguage.Choose(localization.Value, delivery.Account);
        EmailContent content = EmailChangedNoticeComposer.Compose(change.PreviousEmail!, language, command.OccurredAt, support.Value);

        LogSending(logger, change.AccountId, TemplateName, language, envelope.Attempts);

        await sender.SendAsync(content, cancellationToken).ConfigureAwait(false);

        _ = platform.AccountEmailChanges.Remove(change);

        LogSent(logger, change.AccountId, TemplateName, language);
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Sending e-mail changed notice for account {AccountId} with template {Template} in {Language}, attempt {Attempt}.")]
    private static partial void LogSending(ILogger logger, Guid accountId, string template, string language, int attempt);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Sent e-mail changed notice for account {AccountId} with template {Template} in {Language}.")]
    private static partial void LogSent(ILogger logger, Guid accountId, string template, string language);
}