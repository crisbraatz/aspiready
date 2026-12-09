using Aspiready.Core.Common.Paging;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Platform.Organizations.ListPlatformOrganizationMembers;

public static class ListPlatformOrganizationMembersHandler
{
    public static async Task<ListPlatformOrganizationMembersResult> HandleAsync(ListPlatformOrganizationMembersQuery query, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);

        if (!await PlatformAccess.IsActiveAdministratorAsync(platform, query.AccountId, cancellationToken).ConfigureAwait(false))
        {
            return ListPlatformOrganizationMembersResult.Forbidden;
        }

        if (!await platform.Organizations.AnyAsync(organization => organization.Id == query.OrganizationId, cancellationToken).ConfigureAwait(false))
        {
            return ListPlatformOrganizationMembersResult.NotFound;
        }

        IQueryable<Membership> memberships = platform.Memberships
            .AsNoTracking()
            .Where(membership => membership.OrganizationId == query.OrganizationId && membership.Status != MembershipStatus.Removed);

        int total = await memberships.CountAsync(cancellationToken).ConfigureAwait(false);
        int page = ListPaging.ClampToLastPage(query.Page, total);

        var rows = await memberships
            .Join(platform.Users, membership => membership.AccountId, account => account.Id, (membership, account) => new { account.Id, account.Name, account.Email, membership.Role, membership.Status })
            .OrderBy(row => row.Name)
            .ThenBy(row => row.Id)
            .Skip((page - 1) * ListPaging.PageSize)
            .Take(ListPaging.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        PlatformOrganizationMember[] items = [.. rows.Select(row => new PlatformOrganizationMember(row.Id, row.Name, row.Email ?? string.Empty, row.Role, row.Status))];

        return new ListPlatformOrganizationMembersResult(PlatformOrganizationQueryOutcome.Found, items, page, total);
    }
}