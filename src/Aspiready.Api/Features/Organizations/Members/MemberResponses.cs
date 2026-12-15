using Aspiready.Core.Common.Paging;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Organizations.Members;

namespace Aspiready.Api.Features.Organizations.Members;

internal static class MemberResponses
{
    public static MembersResponse ToResponse(MemberPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        MemberResponse[] items = [.. page.Items.Select(member => new MemberResponse(member.AccountId, member.Name, member.Email, member.IsSelf, member.PhotoVersion))];

        return new MembersResponse(items, page.Page, ListPaging.PageSize, page.Total, MembershipRoles.ToText(page.ViewerRole ?? MembershipRole.Member));
    }

    public static MemberDetailResponse ToResponse(MemberDetailResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        MemberDetail member = result.Member!;

        return new MemberDetailResponse(
            member.AccountId,
            member.Name,
            member.Email,
            MembershipRoles.ToText(member.Role),
            MembershipStatuses.ToText(member.Status),
            member.JoinedAt,
            member.IsSelf,
            member.Version,
            MembershipRoles.ToText(result.ViewerRole ?? MembershipRole.Member),
            member.PhotoVersion);
    }
}