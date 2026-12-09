namespace Aspiready.Core.Features.Invitations.MemberInvitations;

internal sealed record RecipientCheck(MemberInvitationOutcome? Rejection, Invitation? Expired);