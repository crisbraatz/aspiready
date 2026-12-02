using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace Aspiready.Core.Infrastructure.Persistence;

public static class PlatformDbContextOptions
{
    public static DbContextOptions<PlatformDbContext> Create(NpgsqlDataSource dataSource)
    {
        ArgumentNullException.ThrowIfNull(dataSource);

        return Builder().UseNpgsql(dataSource, npgsql => npgsql.UsePostgresDefaults()).Options;
    }

    public static DbContextOptions<PlatformDbContext> Create(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        return Builder().UseNpgsql(connectionString, npgsql => npgsql.UsePostgresDefaults()).Options;
    }

    private static DbContextOptionsBuilder<PlatformDbContext> Builder()
    {
        return new DbContextOptionsBuilder<PlatformDbContext>().UseApplicationServiceProvider(PlatformIdentityOptions.ApplicationServices);
    }
}