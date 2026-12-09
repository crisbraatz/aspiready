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
            .Where(membership => membership.AccountId == query.AccountId && membership.Status == MembershipStatus.Active)
            .Join(platform.Organizations.Where(organization => organization.Status != OrganizationStatus.Suspended), membership => membership.OrganizationId, organization => organization.Id, (membership, organization) => new { membership.Role, Organization = organization })
            .OrderBy(joined => joined.Organization.CreatedAt)
            .ThenBy(joined => joined.Organization.Id)
            .Select(joined => new MyOrganizationSummary(
                joined.Organization.Id,
                joined.Organization.Name,
                joined.Organization.Status,
                joined.Organization.LogoObjectId,
                platform.DatabaseLocations.Any(location => location.OrganizationId == joined.Organization.Id && location.LastMigratedAt != null),
                joined.Role))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}