using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Platform;

public static class PlatformAccess
{
    public static async Task<bool> IsActiveAdministratorAsync(PlatformDbContext platform, Guid accountId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);

        return await platform.PlatformAdministrators
            .AnyAsync(
                administrator => administrator.AccountId == accountId
                    && platform.Users.Any(account => account.Id == administrator.AccountId && account.Status == AccountStatus.Active),
                cancellationToken)
            .ConfigureAwait(false);
    }

    public static async Task<bool> ResolveForLockedChangeAsync(PlatformDbContext platform, Guid accountId, CancellationToken cancellationToken)
    {
        if (!await IsActiveAdministratorAsync(platform, accountId, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        await PlatformAdministratorLock.AcquireAsync(platform, cancellationToken).ConfigureAwait(false);

        return await IsActiveAdministratorAsync(platform, accountId, cancellationToken).ConfigureAwait(false);
    }
}