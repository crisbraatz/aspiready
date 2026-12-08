namespace Aspiready.Core.Features.Invitations.Management.ChangeOrganizationInvitationRecipient;

public sealed record ChangeOrganizationInvitationRecipientCommand(Guid AccountId, Guid OrganizationId, string Email, string Language, string? ClientAddress);