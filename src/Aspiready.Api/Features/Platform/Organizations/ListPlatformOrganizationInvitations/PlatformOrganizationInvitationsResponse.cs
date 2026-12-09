namespace Aspiready.Api.Features.Platform.Organizations.ListPlatformOrganizationInvitations;

/// <summary>
/// One page of the pending member invitations of an organization, newest first.
/// </summary>
/// <param name="Items">The invitations of the page.</param>
/// <param name="Page">The page number, starting at 1.</param>
/// <param name="PageSize">The number of invitations per page, always 20.</param>
/// <param name="Total">The number of pending invitations.</param>
internal sealed record PlatformOrganizationInvitationsResponse(IReadOnlyList<PlatformOrganizationInvitationResponse> Items, int Page, int PageSize, int Total);