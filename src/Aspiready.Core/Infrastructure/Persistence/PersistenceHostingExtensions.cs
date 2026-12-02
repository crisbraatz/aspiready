using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Npgsql;

namespace Aspiready.Core.Infrastructure.Persistence;

public static class PersistenceHostingExtensions
{
    public const string PlatformConnectionName = "platform";

    public const int PlatformMaxPoolSize = 20;

    public static TBuilder AddPlatformPersistence<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        string connectionString = builder.Configuration.GetConnectionString(PlatformConnectionName)
            ?? throw new InvalidOperationException($"The connection string '{PlatformConnectionName}' is not configured.");

        NpgsqlConnectionStringBuilder connectionStringBuilder = new(connectionString)
        {
            ApplicationName = builder.Environment.ApplicationName,
            MaxPoolSize = PlatformMaxPoolSize,
            MinPoolSize = 0,
            ConnectionIdleLifetime = 60,
        };

        _ = builder.Services.AddSingleton(_ => new NpgsqlDataSourceBuilder(connectionStringBuilder.ConnectionString).Build());

        _ = builder.Services.Configure<IdentityOptions>(PlatformIdentityOptions.Configure);

        _ = builder.Services.AddOpenTelemetry()
            .WithTracing(tracing => tracing.AddNpgsql());

        return builder;
    }
}