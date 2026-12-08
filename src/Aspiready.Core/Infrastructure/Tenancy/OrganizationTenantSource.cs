using Aspiready.Core.Infrastructure.Persistence;

using JasperFx.Descriptors;
using JasperFx.MultiTenancy;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace Aspiready.Core.Infrastructure.Tenancy;

public sealed class OrganizationTenantSource(OrganizationConnectionFactory connections, NpgsqlDataSource registry) : ITenantedSource<NpgsqlDataSource>, IAsyncDisposable
{
    private IReadOnlyList<Assignment<NpgsqlDataSource>> _assignments = [];

    public DatabaseCardinality Cardinality => DatabaseCardinality.DynamicMultiple;

    public async ValueTask<NpgsqlDataSource> FindAsync(string tenantId)
    {
        NpgsqlDataSource? dataSource = Find(tenantId);

        if (dataSource is not null)
        {
            return dataSource;
        }

        await RefreshAsync().ConfigureAwait(false);

        return Find(tenantId) ?? throw new UnknownTenantIdException(tenantId);
    }

    public async Task RefreshAsync()
    {
        PlatformDbContext platform = new(PlatformDbContextOptions.Create(registry));
        await using (platform.ConfigureAwait(false))
        {
            var locations = await platform.DatabaseLocations
                .AsNoTracking()
                .Where(location => location.LastMigratedAt != null)
                .OrderBy(location => location.OrganizationId)
                .Select(location => new { location.OrganizationId, location.DatabaseName })
                .ToListAsync()
                .ConfigureAwait(false);

            _assignments = [.. locations.Select(location => new Assignment<NpgsqlDataSource>(
                TenantId: TenantIdFor(location.OrganizationId),
                Value: connections.For(location.DatabaseName)))];
        }
    }

    public IReadOnlyList<NpgsqlDataSource> AllActive()
    {
        return [.. _assignments.Select(assignment => assignment.Value)];
    }

    public IReadOnlyList<Assignment<NpgsqlDataSource>> AllActiveByTenant()
    {
        return _assignments;
    }

    public async ValueTask DisposeAsync()
    {
        await registry.DisposeAsync().ConfigureAwait(false);
    }

    public static string TenantIdFor(Guid organizationId)
    {
        return organizationId.ToString("N");
    }

    private NpgsqlDataSource? Find(string tenantId)
    {
        return _assignments.FirstOrDefault(assignment => string.Equals(assignment.TenantId, tenantId, StringComparison.Ordinal))?.Value;
    }
}