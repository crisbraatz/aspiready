namespace Aspiready.Api.Features.Invitations.MemberInvitations.ListPendingMemberInvitations;

/// <summary>
/// One page of pending member invitations, newest first.
/// </summary>
/// <param name="Items">The invitations of the page.</param>
/// <param name="Page">The page number, starting at 1.</param>
/// <param name="PageSize">The number of invitations per page.</param>
/// <param name="Total">The number of pending invitations of the organization.</param>
internal sealed record PendingMemberInvitationsResponse(IReadOnlyList<PendingMemberInvitationResponse> Items, int Page, int PageSize, int Total);