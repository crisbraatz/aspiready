using Aspiready.Core.Infrastructure.Tenancy;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace Aspiready.Core.Infrastructure.Persistence;

public sealed class PlatformDatabaseInitializer(OrganizationConnectionFactory connections, NpgsqlDataSource platform)
{
    public const long LockKey = 0x4153_5049_0001;

    public async Task EnsureAsync(CancellationToken cancellationToken)
    {
        string databaseName = new NpgsqlConnectionStringBuilder(platform.ConnectionString).Database
            ?? throw new InvalidOperationException("The platform connection string has no database name.");

        AdvisoryLock advisoryLock = await AdvisoryLock.AcquireAsync(connections.Maintenance, LockKey, cancellationToken).ConfigureAwait(false);
        await using (advisoryLock.ConfigureAwait(false))
        {
            await PostgresDatabaseCreator.EnsureExistsAsync(connections.Maintenance, databaseName, cancellationToken).ConfigureAwait(false);
            await MigrateAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task MigrateAsync(CancellationToken cancellationToken)
    {
        PlatformDbContext context = new(PlatformDbContextOptions.Create(platform));
        await using (context.ConfigureAwait(false))
        {
            await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}