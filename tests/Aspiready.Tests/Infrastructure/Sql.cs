using Npgsql;

namespace Aspiready.Tests.Infrastructure;

internal static class Sql
{
    public static async Task<T> ScalarAsync<T>(string connectionString, string sql, CancellationToken cancellationToken)
    {
        NpgsqlDataSource dataSource = NpgsqlDataSource.Create(connectionString);
        await using (dataSource.ConfigureAwait(false))
        {
            NpgsqlCommand command = dataSource.CreateCommand(sql);
            await using (command.ConfigureAwait(false))
            {
                object? value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);

                return (T)value!;
            }
        }
    }

    public static async Task ExecuteAsync(string connectionString, string sql, CancellationToken cancellationToken)
    {
        NpgsqlDataSource dataSource = NpgsqlDataSource.Create(connectionString);
        await using (dataSource.ConfigureAwait(false))
        {
            NpgsqlCommand command = dataSource.CreateCommand(sql);
            await using (command.ConfigureAwait(false))
            {
                _ = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }
}