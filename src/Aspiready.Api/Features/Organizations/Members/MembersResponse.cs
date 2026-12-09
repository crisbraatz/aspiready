namespace Aspiready.Api.Features.Organizations.Members;

/// <summary>
/// One page of members, ordered by name.
/// </summary>
/// <param name="Items">The members of the page.</param>
/// <param name="Page">The page number, starting at 1.</param>
/// <param name="PageSize">The number of members per page.</param>
/// <param name="Total">The number of members in the list.</param>
/// <param name="ViewerRole">The role of the signed-in account in the organization, either <c>administrator</c> or <c>member</c>.</param>
internal sealed record MembersResponse(IReadOnlyList<MemberResponse> Items, int Page, int PageSize, int Total, string ViewerRole);