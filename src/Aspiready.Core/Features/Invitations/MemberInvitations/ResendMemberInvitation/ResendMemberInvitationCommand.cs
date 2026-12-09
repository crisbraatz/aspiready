namespace Aspiready.Core.Features.Invitations.MemberInvitations.ResendMemberInvitation;

public sealed record ResendMemberInvitationCommand(Guid AccountId, Guid OrganizationId, Guid InvitationId, string? ClientAddress);