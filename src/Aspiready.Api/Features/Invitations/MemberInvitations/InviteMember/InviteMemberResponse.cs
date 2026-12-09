namespace Aspiready.Api.Features.Invitations.MemberInvitations.InviteMember;

/// <summary>
/// The invitation that was created.
/// </summary>
/// <param name="InvitationId">The identifier of the pending invitation.</param>
internal sealed record InviteMemberResponse(Guid InvitationId);