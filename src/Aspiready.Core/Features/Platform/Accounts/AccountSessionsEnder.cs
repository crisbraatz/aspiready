using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Platform.Accounts;

internal static class AccountSessionsEnder
{
    public static async Task EndAllAsync(PlatformDbContext platform, Guid accountId, CancellationToken cancellationToken)
    {
        _ = await platform.DeviceSessions.Where(session => session.AccountId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        _ = await platform.SignInChallenges.Where(challenge => challenge.AccountId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        _ = await platform.AccountRecoveries.Where(recovery => recovery.AccountId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        _ = await platform.SensitiveOperationGrants.Where(grant => grant.AccountId == accountId && grant.State != GrantState.Consumed).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }
}