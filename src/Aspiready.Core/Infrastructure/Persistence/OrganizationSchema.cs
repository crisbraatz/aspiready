using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Aspiready.Core.Infrastructure.Persistence;

public static class OrganizationSchema
{
    public static string CurrentVersion { get; } = ReadCurrentVersion();

    private static string ReadCurrentVersion()
    {
        return typeof(OrganizationDbContext).Assembly
            .GetTypes()
            .Where(type => type.IsSubclassOf(typeof(Migration)))
            .Select(type => (Type: type, Attribute: (DbContextAttribute?)Attribute.GetCustomAttribute(type, typeof(DbContextAttribute))))
            .Where(candidate => candidate.Attribute?.ContextType == typeof(OrganizationDbContext))
            .Select(candidate => ((MigrationAttribute)Attribute.GetCustomAttribute(candidate.Type, typeof(MigrationAttribute))!).Id)
            .Max(StringComparer.Ordinal)!;
    }
}