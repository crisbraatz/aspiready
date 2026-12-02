using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Infrastructure.Tenancy;

public sealed class OrganizationDatabaseProvisioner(OrganizationConnectionFactory connections)
{
    public async Task<string> ProvisionAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        string databaseName = OrganizationDatabaseName.For(organizationId);

        AdvisoryLock advisoryLock = await AdvisoryLock.AcquireAsync(connections.Maintenance, AdvisoryLock.KeyFor(organizationId), cancellationToken).ConfigureAwait(false);
        await using (advisoryLock.ConfigureAwait(false))
        {
            await PostgresDatabaseCreator.EnsureExistsAsync(connections.Maintenance, databaseName, cancellationToken).ConfigureAwait(false);
            _ = await MigrateAsync(databaseName, cancellationToken).ConfigureAwait(false);
        }

        return databaseName;
    }

    public async Task<string> MigrateAsync(string databaseName, CancellationToken cancellationToken)
    {
        DbContextOptions<OrganizationDbContext> options = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseNpgsql(connections.For(databaseName), npgsql => npgsql.UsePostgresDefaults())
            .Options;

        OrganizationDbContext organization = new(options);
        await using (organization.ConfigureAwait(false))
        {
            await organization.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);

            IEnumerable<string> applied = await organization.Database.GetAppliedMigrationsAsync(cancellationToken).ConfigureAwait(false);

            return applied.LastOrDefault() ?? string.Empty;
        }
    }
}