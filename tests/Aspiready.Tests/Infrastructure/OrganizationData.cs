using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Infrastructure;

internal static class OrganizationData
{
    public static OrganizationDbContext Open(string connectionString)
    {
        ArgumentException.ThrowIfNullOrEmpty(connectionString);

        DbContextOptions<OrganizationDbContext> options = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.UsePostgresDefaults())
            .Options;

        return new OrganizationDbContext(options);
    }

    public static int MigrationCount()
    {
        using OrganizationDbContext organization = Open("Host=localhost;Database=design");

        return organization.Database.GetMigrations().Count();
    }
}