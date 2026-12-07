using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Recovery.CancelRecovery;

public static class CancelRecoveryHandler
{
    public static async Task HandleAsync(CancelRecoveryCommand command, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);

        _ = await platform.AccountRecoveries
            .Where(recovery => recovery.Id == command.RecoveryId && recovery.StateVersion == command.StateVersion)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}