using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Recovery.IssueRecoveryPasskeyChallenge;

public static class IssueRecoveryPasskeyChallengeHandler
{
    public static async Task<IssueRecoveryPasskeyChallengeResult> HandleAsync(
        IssueRecoveryPasskeyChallengeCommand command,
        PlatformDbContext platform,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);

        string challengeHash = command.ChallengeHash;

        int stored = await RecoveryAccess
            .Live(platform, command.RecoveryId, command.StateVersion, timeProvider.GetUtcNow(), RecoveryStage.SessionOpen)
            .ExecuteUpdateAsync(setters => setters.SetProperty(recovery => recovery.PasskeyChallengeHash, challengeHash), cancellationToken)
            .ConfigureAwait(false);

        return new IssueRecoveryPasskeyChallengeResult(stored == 1);
    }
}