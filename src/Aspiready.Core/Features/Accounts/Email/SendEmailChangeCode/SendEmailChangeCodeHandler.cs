using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Wolverine;

namespace Aspiready.Core.Features.Accounts.Email.SendEmailChangeCode;

public static partial class SendEmailChangeCodeHandler
{
    private const string TemplateName = "EmailChangeEmail";

    public static async Task<EmailChangeDelivery?> LoadAsync(SendEmailChangeCodeCommand command, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);

        AccountEmailChange? change = await platform.AccountEmailChanges
            .SingleOrDefaultAsync(candidate => candidate.Id == command.ChangeId, cancellationToken)
            .ConfigureAwait(false);

        if (change is null)
        {
            return null;
        }

        Account? account = await platform.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == change.AccountId, cancellationToken)
            .ConfigureAwait(false);

        return account is null ? null : new EmailChangeDelivery(change, account);
    }

    public static HandlerContinuation Validate(EmailChangeDelivery? delivery, SendEmailChangeCodeCommand command, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (delivery is null)
        {
            return HandlerContinuation.Stop;
        }

        AccountEmailChange change = delivery.Change;
        bool isCurrentRequest = StorableTime.Truncate(change.CodeRequestedAt) == StorableTime.Truncate(command.RequestedAt) && !IsIssuedFor(change);
        bool isLive = change.State == EmailChangeState.CodePending
            && change.ExpiresAt > timeProvider.GetUtcNow()
            && change.FailedAttempts < AccountEmailChange.MaxFailedAttempts;
        bool isEligible = delivery.Account.Status == AccountStatus.Active;

        return isCurrentRequest && isLive && isEligible ? HandlerContinuation.Continue : HandlerContinuation.Stop;
    }

    public static async Task HandleAsync(
        SendEmailChangeCodeCommand command,
        EmailChangeDelivery delivery,
        PlatformDbContext platform,
        IEmailSender sender,
        TimeProvider timeProvider,
        IOptions<LocalizationOptions> localization,
        ILogger<SendEmailChangeCodeCommand> logger,
        Envelope envelope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(delivery);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(envelope);

        AccountEmailChange change = delivery.Change;
        string language = AccountEmailLanguage.Choose(localization.Value, change.Language);
        string? code = change.AddressInUse ? null : EmailChangeCode.Generate();
        EmailContent content = code is null
            ? EmailChangeEmailComposer.ComposeAddressInUse(change.NewEmail, language)
            : EmailChangeEmailComposer.ComposeCode(change.NewEmail, language, code, (int)AccountEmailChange.Lifetime.TotalMinutes);

        LogSending(logger, change.Id, TemplateName, language, envelope.Attempts);

        await sender.SendAsync(content, cancellationToken).ConfigureAwait(false);

        DateTimeOffset now = timeProvider.GetStorableUtcNow();

        change.CodeIssuedAt = now;

        if (code is not null)
        {
            change.CodeHash = EmailChangeCode.Hash(change.Id, code);

            _ = platform.AuditEntries.Add(new AuditEntry
            {
                Id = Guid.CreateVersion7(now),
                OccurredAt = now,
                Action = AuditActions.EmailChangeCodeSent,
                SubjectId = change.AccountId,
            });
        }

        LogSent(logger, change.Id, TemplateName, language);
    }

    private static bool IsIssuedFor(AccountEmailChange change)
    {
        return change.CodeIssuedAt is { } issuedAt && issuedAt >= change.CodeRequestedAt;
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Sending e-mail change message for change {ChangeId} with template {Template} in {Language}, attempt {Attempt}.")]
    private static partial void LogSending(ILogger logger, Guid changeId, string template, string language, int attempt);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Sent e-mail change message for change {ChangeId} with template {Template} in {Language}.")]
    private static partial void LogSent(ILogger logger, Guid changeId, string template, string language);
}