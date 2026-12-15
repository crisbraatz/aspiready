using Aspiready.Core.Common.Paging;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Platform.Organizations;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Platform.Accounts.ListPlatformAccountOrganizations;

public static class ListPlatformAccountOrganizationsHandler
{
    public static async Task<ListPlatformAccountOrganizationsResult> HandleAsync(ListPlatformAccountOrganizationsQuery query, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);

        if (!await PlatformAccess.IsActiveAdministratorAsync(platform, query.AccountId, cancellationToken).ConfigureAwait(false))
        {
            return ListPlatformAccountOrganizationsResult.Forbidden;
        }

        AccountStatus? status = await platform.Users
            .Where(account => account.Id == query.TargetAccountId)
            .Select(account => (AccountStatus?)account.Status)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (status is null or AccountStatus.Deleted)
        {
            return ListPlatformAccountOrganizationsResult.NotFound;
        }

        IQueryable<Membership> memberships = platform.Memberships
            .AsNoTracking()
            .Where(membership => membership.AccountId == query.TargetAccountId && membership.Status != MembershipStatus.Removed);

        int total = await memberships.CountAsync(cancellationToken).ConfigureAwait(false);
        int page = ListPaging.ClampToLastPage(query.Page, total);

        List<OrganizationRow> rows = await memberships
            .Join(platform.Organizations, membership => membership.OrganizationId, organization => organization.Id, (membership, organization) => new { Membership = membership, Organization = organization })
            .OrderBy(joined => joined.Organization.Name == null)
            .ThenBy(joined => joined.Organization.Name)
            .ThenBy(joined => joined.Organization.Id)
            .Skip((page - 1) * ListPaging.PageSize)
            .Take(ListPaging.PageSize)
            .Select(joined => new OrganizationRow(
                joined.Organization.Id,
                joined.Organization.Name,
                joined.Organization.LogoObjectId,
                joined.Membership.Role,
                joined.Membership.Status,
                joined.Organization.Status,
                platform.DatabaseLocations.Any(location => location.OrganizationId == joined.Organization.Id && location.LastMigratedAt != null)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        PlatformAccountOrganization[] items = [.. rows.Select(row => new PlatformAccountOrganization(row.OrganizationId, row.Name, row.LogoObjectId, row.Role, row.MembershipStatus, PlatformOrganizationStatuses.From(row.OrganizationStatus, row.DatabaseReady)))];

        return new ListPlatformAccountOrganizationsResult(PlatformAccountQueryOutcome.Found, items, page, total);
    }

    private sealed record OrganizationRow(Guid OrganizationId, string? Name, Guid? LogoObjectId, MembershipRole Role, MembershipStatus MembershipStatus, OrganizationStatus OrganizationStatus, bool DatabaseReady);
}