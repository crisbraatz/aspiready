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
        IRecoveryDeliveryLimiter deliveryLimiter,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(deliveryLimiter);
        ArgumentNullException.ThrowIfNull(timeProvider);

        await AccountRecoveryRowLock.AcquireAsync(platform, command.RecoveryId, cancellationToken).ConfigureAwait(false);

        DateTimeOffset now = timeProvider.GetStorableUtcNow();
        AccountRecovery? recovery = await RecoveryAccess
            .Live(platform, command.RecoveryId, command.StateVersion, now, RecoveryStage.ProofPending)
            .Where(candidate => candidate.FailedAttempts < AccountRecovery.MaxFailedAttempts)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (recovery is null)
        {
            return (ResendRecoveryCodeResult.Invalid, null);
        }

        if (!AccountRecovery.CanResend(recovery.CodeRequestedAt, now))
        {
            return (ResendRecoveryCodeResult.TooSoon(AccountRecovery.SecondsUntilResend(recovery.CodeRequestedAt, now)), null);
        }

        RecoveryDeliveryDecision delivery = await deliveryLimiter.DecideAsync(recovery.EmailHash, cancellationToken).ConfigureAwait(false);

        if (delivery == RecoveryDeliveryDecision.Unavailable)
        {
            return (ResendRecoveryCodeResult.RateLimitUnavailable, null);
        }

        DateTimeOffset expiresAt = now + AccountRecovery.Lifetime;

        recovery.CodeRequestedAt = now;
        recovery.CodeHash = null;
        recovery.CodeIssuedAt = null;
        recovery.ExpiresAt = expiresAt;

        SendRecoveryCodeEmailCommand? email = delivery == RecoveryDeliveryDecision.Allowed
            ? new SendRecoveryCodeEmailCommand(recovery.Id, now)
            : null;

        return (ResendRecoveryCodeResult.Resent(now + AccountRecovery.ResendInterval, expiresAt), email);
    }
}