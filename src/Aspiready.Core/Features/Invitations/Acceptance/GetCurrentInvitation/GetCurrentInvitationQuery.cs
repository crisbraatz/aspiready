namespace Aspiready.Core.Features.Invitations.Acceptance.GetCurrentInvitation;

public sealed record GetCurrentInvitationQuery(Guid InvitationId, string TokenHash);