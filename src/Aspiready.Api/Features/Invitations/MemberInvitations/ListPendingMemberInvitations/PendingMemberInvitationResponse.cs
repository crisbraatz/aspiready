namespace Aspiready.Api.Features.Invitations.MemberInvitations.ListPendingMemberInvitations;

/// <summary>
/// A pending member invitation.
/// </summary>
/// <param name="InvitationId">The identifier of the invitation.</param>
/// <param name="Email">The e-mail address the invitation was sent to.</param>
/// <param name="Role">The role the person receives, either <c>administrator</c> or <c>member</c>.</param>
/// <param name="SentAt">When the e-mail was sent. Null while the e-mail is still being sent.</param>
/// <param name="ExpiresAt">When the link stops working.</param>
/// <param name="Expired">Whether the link already expired unused. The invitation can still be resent, changed or cancelled.</param>
internal sealed record PendingMemberInvitationResponse(Guid InvitationId, string Email, string Role, DateTimeOffset? SentAt, DateTimeOffset ExpiresAt, bool Expired);