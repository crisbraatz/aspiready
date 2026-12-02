using Npgsql;

namespace Aspiready.Core.Infrastructure.Tenancy;

public static class PostgresDatabaseCreator
{
    private const string ExistsSql = "SELECT count(*) FROM pg_database WHERE datname = $1";

    public static async Task EnsureExistsAsync(NpgsqlDataSource maintenance, string databaseName, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(maintenance);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseName);

        NpgsqlCommand exists = maintenance.CreateCommand(ExistsSql);
        await using (exists.ConfigureAwait(false))
        {
            _ = exists.Parameters.AddWithValue(databaseName);

            long count = (long)(await exists.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))!;

            if (count > 0)
            {
                return;
            }
        }

        using NpgsqlCommandBuilder commandBuilder = new();
        string quotedName = commandBuilder.QuoteIdentifier(databaseName);

        NpgsqlCommand create = maintenance.CreateCommand($"CREATE DATABASE {quotedName} TEMPLATE template0 ENCODING 'UTF8'");
        await using (create.ConfigureAwait(false))
        {
            _ = await create.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}