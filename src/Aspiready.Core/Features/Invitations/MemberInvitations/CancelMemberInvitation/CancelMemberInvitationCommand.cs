namespace Aspiready.Core.Features.Invitations.MemberInvitations.CancelMemberInvitation;

public sealed record CancelMemberInvitationCommand(Guid AccountId, Guid OrganizationId, Guid InvitationId, string? ClientAddress);