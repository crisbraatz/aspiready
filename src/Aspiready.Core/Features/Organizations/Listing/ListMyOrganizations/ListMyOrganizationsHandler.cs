using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Organizations.Listing.ListMyOrganizations;

public static class ListMyOrganizationsHandler
{
    public static async Task<IReadOnlyList<MyOrganizationSummary>> HandleAsync(ListMyOrganizationsQuery query, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);

        return await platform.Memberships
            .AsNoTracking()
            .Where(membership => membership.AccountId == query.AccountId && membership.Status == MembershipStatus.Active && membership.Role == MembershipRole.Administrator)
            .Join(platform.Organizations, membership => membership.OrganizationId, organization => organization.Id, (membership, organization) => organization)
            .OrderBy(organization => organization.CreatedAt)
            .ThenBy(organization => organization.Id)
            .Select(organization => new MyOrganizationSummary(
                organization.Id,
                organization.Name,
                organization.Status,
                organization.LogoObjectId,
                platform.DatabaseLocations.Any(location => location.OrganizationId == organization.Id && location.LastMigratedAt != null)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}