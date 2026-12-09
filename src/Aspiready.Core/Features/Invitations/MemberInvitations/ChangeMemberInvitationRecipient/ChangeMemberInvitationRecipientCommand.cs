namespace Aspiready.Core.Features.Invitations.MemberInvitations.ChangeMemberInvitationRecipient;

public sealed record ChangeMemberInvitationRecipientCommand(Guid AccountId, Guid OrganizationId, Guid InvitationId, string Email, string? ClientAddress);