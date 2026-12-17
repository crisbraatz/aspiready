using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Recovery;

public static class AccountRecoveryRowLock
{
    public static async Task AcquireAsync(PlatformDbContext platform, Guid recoveryId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);

        _ = await platform.Database
            .ExecuteSqlAsync($"""SELECT 1 FROM "AccountRecoveries" WHERE "Id" = {recoveryId} FOR UPDATE""", cancellationToken)
            .ConfigureAwait(false);
    }
}