using Aspiready.Core.Common.Paging;
using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Core.Features.Organizations.Members.ListMembers;

public static class ListMembersHandler
{
    public static async Task<MemberPage> HandleAsync(ListMembersQuery query, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);

        int page = ListPaging.NormalizePage(query.Page);
        OrganizationAccessLevel level = await OrganizationAccess.ResolveForMembersAsync(platform, query.AccountId, query.OrganizationId, cancellationToken).ConfigureAwait(false);

        return level == OrganizationAccessLevel.None
            ? MemberPage.OrganizationNotFound(page)
            : await MemberPages.LoadAsync(platform, query.AccountId, ViewerRoles.From(level), query.OrganizationId, MembershipStatus.Active, page, cancellationToken).ConfigureAwait(false);
    }
}