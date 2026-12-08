namespace Aspiready.Core.Features.Organizations.Logo;

public static class OrganizationLogo
{
    public static string ObjectKey(Guid organizationId, Guid objectId)
    {
        return $"orgs/{organizationId:N}/logo/{objectId:N}";
    }
}