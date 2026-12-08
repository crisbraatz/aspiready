namespace Aspiready.Core.Features.Invitations.Management;

public enum InvitationManagementOutcome
{
    Succeeded,
    NotPlatformAdministrator,
    OrganizationNotFound,
    NotPending,
}