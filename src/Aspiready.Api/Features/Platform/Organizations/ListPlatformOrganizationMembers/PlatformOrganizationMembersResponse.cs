namespace Aspiready.Api.Features.Platform.Organizations.ListPlatformOrganizationMembers;

/// <summary>
/// One page of the members of an organization, ordered by name.
/// </summary>
/// <param name="Items">The members of the page.</param>
/// <param name="Page">The page number, starting at 1.</param>
/// <param name="PageSize">The number of members per page, always 20.</param>
/// <param name="Total">The number of active and blocked members.</param>
internal sealed record PlatformOrganizationMembersResponse(IReadOnlyList<PlatformOrganizationMemberResponse> Items, int Page, int PageSize, int Total);