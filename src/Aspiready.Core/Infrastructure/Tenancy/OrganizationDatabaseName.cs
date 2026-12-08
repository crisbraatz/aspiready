using System.Text.RegularExpressions;

namespace Aspiready.Core.Infrastructure.Tenancy;

public static partial class OrganizationDatabaseName
{
    public const string Prefix = "org_";

    public static string For(Guid organizationId)
    {
        return Prefix + organizationId.ToString("N");
    }

    public static bool IsValid(string? databaseName)
    {
        return databaseName is not null && Pattern().IsMatch(databaseName);
    }

    public static string Require(string databaseName)
    {
        return IsValid(databaseName) ? databaseName : throw new ArgumentException("The database name is not an organization database name.", nameof(databaseName));
    }

    [GeneratedRegex(@"^org_[0-9a-f]{32}\z", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Pattern();
}