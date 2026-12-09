namespace Aspiready.Core.Features.Organizations.Members;

internal static class ViewerRoles
{
    public static MembershipRole From(OrganizationAccessLevel level)
    {
        return level == OrganizationAccessLevel.Administrator ? MembershipRole.Administrator : MembershipRole.Member;
    }
}