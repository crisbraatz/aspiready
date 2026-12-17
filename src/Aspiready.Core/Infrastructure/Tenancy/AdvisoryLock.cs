using System.Buffers.Binary;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace Aspiready.Core.Infrastructure.Tenancy;

public sealed class AdvisoryLock : IAsyncDisposable
{
    private readonly NpgsqlConnection _connection;

    private readonly long _key;

    private AdvisoryLock(NpgsqlConnection connection, long key)
    {
        _connection = connection;
        _key = key;
    }

    public static long KeyFor(Guid id)
    {
        Span<byte> bytes = stackalloc byte[16];
        _ = id.TryWriteBytes(bytes, bigEndian: true, out _);

        return BinaryPrimitives.ReadInt64BigEndian(bytes[8..]);
    }

    public static long KeyFor(long scope, Guid id)
    {
        return KeyFor(id) ^ scope;
    }

    public static async Task AcquireForTransactionAsync(DbContext database, long key, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(database);

        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A transaction-scoped advisory lock requires an active database transaction.");
        }

        _ = await database.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({key})", cancellationToken).ConfigureAwait(false);
    }

    public static async Task<AdvisoryLock> AcquireAsync(NpgsqlDataSource dataSource, long key, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dataSource);

        NpgsqlConnection connection = await dataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            NpgsqlCommand command = new("SELECT pg_advisory_lock($1)", connection);
            await using (command.ConfigureAwait(false))
            {
                _ = command.Parameters.AddWithValue(key);
                _ = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        return new AdvisoryLock(connection, key);
    }

    public async ValueTask DisposeAsync()
    {
        NpgsqlCommand command = new("SELECT pg_advisory_unlock($1)", _connection);
        await using (command.ConfigureAwait(false))
        {
            _ = command.Parameters.AddWithValue(_key);
            _ = await command.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
        }

        await _connection.DisposeAsync().ConfigureAwait(false);
    }
}