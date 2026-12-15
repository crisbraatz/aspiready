using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Deletion;

public static class AccountDeletionBlockers
{
    public static async Task<IReadOnlyList<AccountDeletionBlocker>> FindAsync(PlatformDbContext platform, Guid accountId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);

        List<AccountDeletionBlocker> blockers = [];

        if (await IsSoleActivePlatformAdministratorAsync(platform, accountId, cancellationToken).ConfigureAwait(false))
        {
            blockers.Add(AccountDeletionBlocker.SolePlatformAdministrator);
        }

        var organizations = await platform.Memberships
            .AsNoTracking()
            .Where(membership => membership.AccountId == accountId && membership.Status == MembershipStatus.Active && membership.Role == MembershipRole.Administrator)
            .Where(membership => !platform.Memberships.Any(other =>
                other.OrganizationId == membership.OrganizationId
                && other.AccountId != accountId
                && other.Role == MembershipRole.Administrator
                && other.Status == MembershipStatus.Active
                && platform.Users.Any(account => account.Id == other.AccountId && account.Status == AccountStatus.Active)))
            .Join(platform.Organizations, membership => membership.OrganizationId, organization => organization.Id, (membership, organization) => new { organization.Id, organization.Name, organization.Status })
            .OrderBy(organization => organization.Name == null)
            .ThenBy(organization => organization.Name)
            .ThenBy(organization => organization.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        blockers.AddRange(organizations.Select(organization => new AccountDeletionBlocker(AccountDeletionBlockerKind.OrganizationAdministrator, organization.Id, organization.Name, organization.Status)));

        return blockers;
    }

    private static async Task<bool> IsSoleActivePlatformAdministratorAsync(PlatformDbContext platform, Guid accountId, CancellationToken cancellationToken)
    {
        bool isAdministrator = await platform.PlatformAdministrators
            .AnyAsync(administrator => administrator.AccountId == accountId, cancellationToken)
            .ConfigureAwait(false);

        return isAdministrator && !await platform.PlatformAdministrators
            .AnyAsync(
                administrator => administrator.AccountId != accountId
                    && platform.Users.Any(account => account.Id == administrator.AccountId && account.Status == AccountStatus.Active),
                cancellationToken)
            .ConfigureAwait(false);
    }
}