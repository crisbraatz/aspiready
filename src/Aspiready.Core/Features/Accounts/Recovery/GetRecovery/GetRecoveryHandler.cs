using Aspiready.Core.Common.Time;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Recovery.GetRecovery;

public static class GetRecoveryHandler
{
    public static async Task<GetRecoveryResult> HandleAsync(GetRecoveryQuery query, PlatformDbContext platform, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);

        AccountRecovery? recovery = await RecoveryAccess
            .Live(platform, query.RecoveryId, query.StateVersion, timeProvider.GetStorableUtcNow())
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return recovery is null
            ? GetRecoveryResult.Invalid
            : recovery.Stage == RecoveryStage.ProofPending
            ? ProofState(recovery)
            : SessionState(recovery);
    }

    private static GetRecoveryResult ProofState(AccountRecovery recovery)
    {
        return recovery.FailedAttempts < AccountRecovery.MaxFailedAttempts
            ? new GetRecoveryResult(
                GetRecoveryOutcome.Found,
                RecoveryStage.ProofPending,
                recovery.ExpiresAt,
                recovery.CodeRequestedAt + AccountRecovery.ResendInterval,
                AccountRecovery.MaxFailedAttempts - recovery.FailedAttempts,
                PasskeyRegistered: null,
                TotpRequired: null,
                TotpConfirmed: null,
                recovery.EmailHash)
            : GetRecoveryResult.Invalid;
    }

    private static GetRecoveryResult SessionState(AccountRecovery recovery)
    {
        return new GetRecoveryResult(
            GetRecoveryOutcome.Found,
            RecoveryStage.SessionOpen,
            recovery.ExpiresAt,
            ResendAvailableAt: null,
            AttemptsRemaining: null,
            recovery.PendingPasskey is not null,
            recovery.TotpRequired,
            recovery.TotpConfirmedAt is not null,
            recovery.EmailHash);
    }
}