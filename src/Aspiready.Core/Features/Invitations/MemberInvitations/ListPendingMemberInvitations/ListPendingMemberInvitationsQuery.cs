namespace Aspiready.Core.Features.Invitations.MemberInvitations.ListPendingMemberInvitations;

public sealed record ListPendingMemberInvitationsQuery(Guid AccountId, Guid OrganizationId, int Page);