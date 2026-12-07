using Aspiready.Core.Common.Time;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Recovery.CheckRecoveryResend;

public static class CheckRecoveryResendHandler
{
    public static async Task<CheckRecoveryResendResult> HandleAsync(
        CheckRecoveryResendQuery query,
        PlatformDbContext platform,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset now = timeProvider.GetStorableUtcNow();

        AccountRecovery? recovery = await RecoveryAccess
            .Live(platform, query.RecoveryId, query.StateVersion, now, RecoveryStage.ProofPending)
            .Where(candidate => candidate.FailedAttempts < AccountRecovery.MaxFailedAttempts)
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return recovery switch
        {
            null => CheckRecoveryResendResult.Invalid,
            _ when AccountRecovery.CanResend(recovery.CodeRequestedAt, now) => CheckRecoveryResendResult.Allowed(recovery.EmailHash),
            _ => CheckRecoveryResendResult.TooSoon(AccountRecovery.SecondsUntilResend(recovery.CodeRequestedAt, now)),
        };
    }
}