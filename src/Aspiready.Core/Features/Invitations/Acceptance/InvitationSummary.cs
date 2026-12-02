namespace Aspiready.Core.Features.Invitations.Acceptance;

public sealed record InvitationSummary(Guid InvitationId, string Email, DateTimeOffset ExpiresAt, string Language);