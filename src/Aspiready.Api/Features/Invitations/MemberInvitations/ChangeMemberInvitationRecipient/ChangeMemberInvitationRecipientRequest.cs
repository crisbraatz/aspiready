namespace Aspiready.Api.Features.Invitations.MemberInvitations.ChangeMemberInvitationRecipient;

/// <summary>
/// The new recipient of a pending member invitation.
/// </summary>
/// <param name="Email">A single e-mail address of at most 256 characters, with no display name.</param>
internal sealed record ChangeMemberInvitationRecipientRequest(string? Email);