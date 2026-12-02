using Npgsql;

using Respawn;
using Respawn.Graph;

namespace Aspiready.Tests.Infrastructure;

internal static class DatabaseReset
{
    private const string OrganizationDatabasesSql = "SELECT datname FROM pg_database WHERE datname LIKE 'org\\_%' ORDER BY datname";

    private const string UserTablesSql = "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE' AND table_name <> '__EFMigrationsHistory'";

    public static async Task ResetOrganizationsAsync(string serverConnectionString, CancellationToken cancellationToken)
    {
        NpgsqlDataSource server = NpgsqlDataSource.Create(serverConnectionString);
        List<string> databases = [];

        await using (server.ConfigureAwait(false))
        {
            NpgsqlCommand list = server.CreateCommand(OrganizationDatabasesSql);
            await using (list.ConfigureAwait(false))
            {
                NpgsqlDataReader reader = await list.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                await using (reader.ConfigureAwait(false))
                {
                    while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    {
                        databases.Add(reader.GetString(0));
                    }
                }
            }
        }

        foreach (string database in databases)
        {
            NpgsqlConnectionStringBuilder builder = new(serverConnectionString) { Database = database };

            await ResetAsync(builder.ConnectionString, cancellationToken).ConfigureAwait(false);
        }
    }

    public static async Task ResetAsync(string connectionString, CancellationToken cancellationToken)
    {
        long tables = await Sql.ScalarAsync<long>(connectionString, UserTablesSql, cancellationToken).ConfigureAwait(false);

        if (tables == 0)
        {
            return;
        }

        NpgsqlConnection connection = new(connectionString);
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

            Respawner respawner = await Respawner.CreateAsync(
                connection,
                new RespawnerOptions
                {
                    DbAdapter = DbAdapter.Postgres,
                    SchemasToInclude = ["public"],
                    TablesToIgnore = [new Table("__EFMigrationsHistory")],
                }).ConfigureAwait(false);

            await respawner.ResetAsync(connection).ConfigureAwait(false);
        }
    }
}