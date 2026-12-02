using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Aspiready.Core.Infrastructure.Persistence;

public sealed class OrganizationDbContextFactory : IDesignTimeDbContextFactory<OrganizationDbContext>
{
    public OrganizationDbContext CreateDbContext(string[] args)
    {
        DbContextOptions<OrganizationDbContext> options = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseNpgsql("Host=localhost;Database=design", npgsql => npgsql.UsePostgresDefaults())
            .Options;

        return new OrganizationDbContext(options);
    }
}