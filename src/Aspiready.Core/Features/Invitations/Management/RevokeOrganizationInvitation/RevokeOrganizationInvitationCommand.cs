namespace Aspiready.Core.Features.Invitations.Management.RevokeOrganizationInvitation;

public sealed record RevokeOrganizationInvitationCommand(Guid AccountId, Guid OrganizationId, string? ClientAddress);