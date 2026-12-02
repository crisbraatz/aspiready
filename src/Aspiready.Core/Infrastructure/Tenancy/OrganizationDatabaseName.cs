namespace Aspiready.Core.Infrastructure.Tenancy;

public static class OrganizationDatabaseName
{
    public const string Prefix = "org_";

    public static string For(Guid organizationId)
    {
        return Prefix + organizationId.ToString("N");
    }
}