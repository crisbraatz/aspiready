using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;

using Npgsql;

namespace Aspiready.Tests.Infrastructure;

internal static class PlatformDatabase
{
    public static async Task EnsureAsync(string serverConnectionString, string platformConnectionString, CancellationToken cancellationToken)
    {
        OrganizationConnectionFactory connections = new(serverConnectionString, "tests");
        await using (connections.ConfigureAwait(false))
        {
            NpgsqlDataSource platform = NpgsqlDataSource.Create(platformConnectionString);
            await using (platform.ConfigureAwait(false))
            {
                await new PlatformDatabaseInitializer(connections, platform).EnsureAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }
}