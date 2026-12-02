using System.Collections.Concurrent;

using Npgsql;

namespace Aspiready.Core.Infrastructure.Tenancy;

public sealed class OrganizationConnectionFactory : IAsyncDisposable
{
    public const int MaxPoolSize = 5;

    public const int MaintenanceMaxPoolSize = 3;

    private const int IdleLifetimeSeconds = 60;

    private readonly ConcurrentDictionary<string, Lazy<NpgsqlDataSource>> _dataSources = new(StringComparer.Ordinal);

    private readonly NpgsqlConnectionStringBuilder _server;

    public OrganizationConnectionFactory(string serverConnectionString, string applicationName)
    {
        _server = new NpgsqlConnectionStringBuilder(serverConnectionString)
        {
            ApplicationName = applicationName,
            MinPoolSize = 0,
            ConnectionIdleLifetime = IdleLifetimeSeconds,
        };

        NpgsqlConnectionStringBuilder maintenance = new(_server.ConnectionString)
        {
            Database = "postgres",
            MaxPoolSize = MaintenanceMaxPoolSize,
        };

        Maintenance = NpgsqlDataSource.Create(maintenance.ConnectionString);
    }

    public NpgsqlDataSource Maintenance { get; }

    public NpgsqlDataSource For(string databaseName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseName);

        Lazy<NpgsqlDataSource> dataSource = _dataSources.GetOrAdd(
            databaseName,
            name => new Lazy<NpgsqlDataSource>(() => Build(name)));

        return dataSource.Value;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (Lazy<NpgsqlDataSource> dataSource in _dataSources.Values)
        {
            if (dataSource.IsValueCreated)
            {
                await dataSource.Value.DisposeAsync().ConfigureAwait(false);
            }
        }

        await Maintenance.DisposeAsync().ConfigureAwait(false);
    }

    private NpgsqlDataSource Build(string databaseName)
    {
        NpgsqlConnectionStringBuilder builder = new(_server.ConnectionString)
        {
            Database = databaseName,
            MaxPoolSize = MaxPoolSize,
        };

        return NpgsqlDataSource.Create(builder.ConnectionString);
    }
}