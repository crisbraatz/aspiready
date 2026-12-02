namespace Aspiready.Api.Features.Invitations.Acceptance;

internal sealed record InvitationAcceptanceState(Guid InvitationId, string TokenHash, Guid AccountId, DateTimeOffset ExpiresAt);