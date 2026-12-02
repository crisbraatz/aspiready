using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Aspiready.Core.Infrastructure.Persistence;

public static class NpgsqlOptionsExtensions
{
    public const int PostgresMajorVersion = 19;

    public static NpgsqlDbContextOptionsBuilder UsePostgresDefaults(this NpgsqlDbContextOptionsBuilder options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return options.SetPostgresVersion(PostgresMajorVersion, 0);
    }
}