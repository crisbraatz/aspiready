using Microsoft.EntityFrameworkCore.Design;

namespace Aspiready.Core.Infrastructure.Persistence;

public sealed class PlatformDbContextFactory : IDesignTimeDbContextFactory<PlatformDbContext>
{
    public PlatformDbContext CreateDbContext(string[] args)
    {
        return new PlatformDbContext(PlatformDbContextOptions.Create("Host=localhost;Database=design"));
    }
}