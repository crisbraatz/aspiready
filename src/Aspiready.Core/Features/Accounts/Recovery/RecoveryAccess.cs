using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Core.Features.Accounts.Recovery;

public static class RecoveryAccess
{
    public static IQueryable<AccountRecovery> Live(PlatformDbContext platform, Guid recoveryId, Guid stateVersion, DateTimeOffset now, RecoveryStage? stage = null)
    {
        ArgumentNullException.ThrowIfNull(platform);

        IQueryable<AccountRecovery> live = platform.AccountRecoveries
            .Where(recovery => recovery.Id == recoveryId && recovery.StateVersion == stateVersion && recovery.ExpiresAt > now);

        return stage is null ? live : live.Where(recovery => recovery.Stage == stage.Value);
    }
}