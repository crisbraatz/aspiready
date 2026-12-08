namespace Aspiready.Core.Features.Invitations.Management.ResendOrganizationInvitation;

public sealed record ResendOrganizationInvitationCommand(Guid AccountId, Guid OrganizationId, string? ClientAddress);