using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Platform;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Profile.Photo;

public static class AccountPhotoAccess
{
    public static async Task<bool> CanViewAsync(PlatformDbContext platform, Guid viewerAccountId, Guid photoAccountId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);

        if (viewerAccountId == photoAccountId)
        {
            return true;
        }

        bool viewerIsActive = await platform.Users
            .AnyAsync(account => account.Id == viewerAccountId && account.Status == AccountStatus.Active, cancellationToken)
            .ConfigureAwait(false);

        return viewerIsActive
            && (await PlatformAccess.IsActiveAdministratorAsync(platform, viewerAccountId, cancellationToken).ConfigureAwait(false)
                || await SharesOrganizationAsync(platform, viewerAccountId, photoAccountId, cancellationToken).ConfigureAwait(false));
    }

    private static async Task<bool> SharesOrganizationAsync(PlatformDbContext platform, Guid viewerAccountId, Guid photoAccountId, CancellationToken cancellationToken)
    {
        return await platform.Memberships
            .Where(target => target.AccountId == photoAccountId && (target.Status == MembershipStatus.Active || target.Status == MembershipStatus.Blocked))
            .AnyAsync(
                target => platform.Organizations.Any(organization => organization.Id == target.OrganizationId && organization.Status == OrganizationStatus.Active)
                    && platform.Memberships.Any(viewer => viewer.AccountId == viewerAccountId
                        && viewer.OrganizationId == target.OrganizationId
                        && viewer.Status == MembershipStatus.Active
                        && (target.Status == MembershipStatus.Active || viewer.Role == MembershipRole.Administrator)),
                cancellationToken)
            .ConfigureAwait(false);
    }
}