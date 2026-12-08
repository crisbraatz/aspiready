namespace Aspiready.Core.Features.Invitations.Acceptance.JoinOrganization;

public sealed record JoinOrganizationCommand(Guid InvitationId, string TokenHash, Guid AccountId, string? ClientAddress);