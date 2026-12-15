using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Deletion.GetAccountDeletion;

public static class GetAccountDeletionHandler
{
    public static async Task<GetAccountDeletionResult> HandleAsync(GetAccountDeletionQuery query, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);

        bool active = await platform.Users
            .AnyAsync(account => account.Id == query.AccountId && account.Status == AccountStatus.Active, cancellationToken)
            .ConfigureAwait(false);

        if (!active)
        {
            return GetAccountDeletionResult.NotFound;
        }

        IReadOnlyList<AccountDeletionBlocker> blockers = await AccountDeletionBlockers.FindAsync(platform, query.AccountId, cancellationToken).ConfigureAwait(false);

        return new GetAccountDeletionResult(GetAccountDeletionOutcome.Found, blockers);
    }
}