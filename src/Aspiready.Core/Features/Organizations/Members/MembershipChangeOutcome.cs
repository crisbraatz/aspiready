namespace Aspiready.Core.Features.Organizations.Members;

public enum MembershipChangeOutcome
{
    Succeeded,
    OrganizationNotFound,
    Forbidden,
    MembershipNotFound,
    VersionMismatch,
    Self,
    LastAdministrator,
}