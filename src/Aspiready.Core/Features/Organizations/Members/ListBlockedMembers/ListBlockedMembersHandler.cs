using Aspiready.Core.Common.Paging;
using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Core.Features.Organizations.Members.ListBlockedMembers;

public static class ListBlockedMembersHandler
{
    public static async Task<MemberPage> HandleAsync(ListBlockedMembersQuery query, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);

        int page = ListPaging.NormalizePage(query.Page);
        OrganizationAccessLevel level = await OrganizationAccess.ResolveForMembersAsync(platform, query.AccountId, query.OrganizationId, cancellationToken).ConfigureAwait(false);

        return level == OrganizationAccessLevel.None
            ? MemberPage.OrganizationNotFound(page)
            : level != OrganizationAccessLevel.Administrator
            ? MemberPage.Forbidden(page)
            : await MemberPages.LoadAsync(platform, query.AccountId, MembershipRole.Administrator, query.OrganizationId, MembershipStatus.Blocked, page, cancellationToken).ConfigureAwait(false);
    }
}