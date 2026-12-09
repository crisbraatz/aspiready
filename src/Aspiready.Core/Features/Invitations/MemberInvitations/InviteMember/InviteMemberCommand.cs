using Aspiready.Core.Features.Organizations;

namespace Aspiready.Core.Features.Invitations.MemberInvitations.InviteMember;

public sealed record InviteMemberCommand(Guid AccountId, Guid OrganizationId, string Email, MembershipRole Role, string Language, string? ClientAddress);