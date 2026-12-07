using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.Recovery.SendRecoveryCodeEmail;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Recovery.ResendRecoveryCode;

public static class ResendRecoveryCodeHandler
{
    public static async Task<(ResendRecoveryCodeResult, SendRecoveryCodeEmailCommand?)> HandleAsync(
        ResendRecoveryCodeCommand command,
        PlatformDbContext platform,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset now = timeProvider.GetStorableUtcNow();
        DateTimeOffset resendableSince = now - AccountRecovery.ResendInterval;
        DateTimeOffset expiresAt = now + AccountRecovery.Lifetime;

        int renewed = await RecoveryAccess
            .Live(platform, command.RecoveryId, command.StateVersion, now, RecoveryStage.ProofPending)
            .Where(recovery => recovery.FailedAttempts < AccountRecovery.MaxFailedAttempts && recovery.CodeRequestedAt <= resendableSince)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(recovery => recovery.CodeRequestedAt, now)
                    .SetProperty(recovery => recovery.CodeHash, (string?)null)
                    .SetProperty(recovery => recovery.CodeIssuedAt, (DateTimeOffset?)null)
                    .SetProperty(recovery => recovery.ExpiresAt, expiresAt),
                cancellationToken)
            .ConfigureAwait(false);

        if (renewed == 1)
        {
            SendRecoveryCodeEmailCommand? delivery = command.CodeDeliveryAllowed ? new SendRecoveryCodeEmailCommand(command.RecoveryId, now) : null;

            return (ResendRecoveryCodeResult.Resent(now + AccountRecovery.ResendInterval, expiresAt), delivery);
        }

        DateTimeOffset? requestedAt = await RecoveryAccess
            .Live(platform, command.RecoveryId, command.StateVersion, now, RecoveryStage.ProofPending)
            .Where(recovery => recovery.FailedAttempts < AccountRecovery.MaxFailedAttempts)
            .Select(recovery => (DateTimeOffset?)recovery.CodeRequestedAt)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        ResendRecoveryCodeResult refusal = requestedAt is null
            ? ResendRecoveryCodeResult.Invalid
            : ResendRecoveryCodeResult.TooSoon(AccountRecovery.SecondsUntilResend(requestedAt.Value, now));

        return (refusal, null);
    }
}