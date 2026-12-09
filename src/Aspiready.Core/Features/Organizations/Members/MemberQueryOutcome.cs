namespace Aspiready.Core.Features.Organizations.Members;

public enum MemberQueryOutcome
{
    Found,
    Forbidden,
    OrganizationNotFound,
    MembershipNotFound,
}