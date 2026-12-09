using Aspiready.Core.Features.Organizations;

namespace Aspiready.Core.Features.Invitations.MemberInvitations.ListPendingMemberInvitations;

public sealed record PendingMemberInvitation(Guid InvitationId, string Email, MembershipRole Role, DateTimeOffset? SentAt, DateTimeOffset ExpiresAt, bool Expired);