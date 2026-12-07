using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Wolverine;

namespace Aspiready.Core.Features.Accounts.Recovery.SendRecoveryCodeEmail;

public static partial class SendRecoveryCodeEmailHandler
{
    private const string TemplateName = "RecoveryCodeEmail";

    public static async Task<RecoveryCodeDelivery?> LoadAsync(SendRecoveryCodeEmailCommand command, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);

        AccountRecovery? recovery = await platform.AccountRecoveries
            .SingleOrDefaultAsync(candidate => candidate.Id == command.RecoveryId, cancellationToken)
            .ConfigureAwait(false);

        if (recovery?.AccountId is not { } accountId)
        {
            return null;
        }

        Account? account = await platform.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == accountId, cancellationToken)
            .ConfigureAwait(false);

        return account is null ? null : new RecoveryCodeDelivery(recovery, account);
    }

    public static HandlerContinuation Validate(RecoveryCodeDelivery? delivery, SendRecoveryCodeEmailCommand command, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (delivery is null)
        {
            return HandlerContinuation.Stop;
        }

        AccountRecovery recovery = delivery.Recovery;
        bool isCurrentRequest = StorableTime.Truncate(recovery.CodeRequestedAt) == StorableTime.Truncate(command.RequestedAt) && !IsIssuedFor(recovery);
        bool isLive = recovery.Stage == RecoveryStage.ProofPending
            && recovery.ExpiresAt > timeProvider.GetUtcNow()
            && recovery.FailedAttempts < AccountRecovery.MaxFailedAttempts;
        bool isEligible = delivery.Account is { Status: AccountStatus.Active, EmailConfirmed: true, Email: not null };

        return isCurrentRequest && isLive && isEligible ? HandlerContinuation.Continue : HandlerContinuation.Stop;
    }

    public static async Task HandleAsync(
        SendRecoveryCodeEmailCommand command,
        RecoveryCodeDelivery delivery,
        PlatformDbContext platform,
        IEmailSender sender,
        TimeProvider timeProvider,
        IOptions<LocalizationOptions> localization,
        ILogger<SendRecoveryCodeEmailCommand> logger,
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

        AccountRecovery recovery = delivery.Recovery;
        string language = AccountEmailLanguage.Choose(localization.Value, delivery.Account);
        string code = RecoveryCode.Generate();
        EmailContent content = RecoveryCodeEmailComposer.Compose(delivery.Account.Email!, language, code, (int)AccountRecovery.Lifetime.TotalMinutes);

        LogSending(logger, recovery.Id, TemplateName, language, envelope.Attempts);

        await sender.SendAsync(content, cancellationToken).ConfigureAwait(false);

        DateTimeOffset now = timeProvider.GetStorableUtcNow();

        recovery.CodeHash = RecoveryCode.Hash(recovery.Id, code);
        recovery.CodeIssuedAt = now;

        _ = platform.AuditEntries.Add(new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            Action = AuditActions.RecoveryCodeSent,
            SubjectId = delivery.Account.Id,
        });

        LogSent(logger, recovery.Id, TemplateName, language);
    }

    private static bool IsIssuedFor(AccountRecovery recovery)
    {
        return recovery.CodeIssuedAt is { } issuedAt && issuedAt >= recovery.CodeRequestedAt;
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Sending recovery code for recovery {RecoveryId} with template {Template} in {Language}, attempt {Attempt}.")]
    private static partial void LogSending(ILogger logger, Guid recoveryId, string template, string language, int attempt);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Sent recovery code for recovery {RecoveryId} with template {Template} in {Language}.")]
    private static partial void LogSent(ILogger logger, Guid recoveryId, string template, string language);
}