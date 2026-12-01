using Microsoft.Extensions.Hosting;

namespace Aspiready.Core.Infrastructure.Hosting;

public static class HostDefaultsExtensions
{
    public static TBuilder AddHostDefaults<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.AddOpenTelemetryDefaults();
        _ = builder.AddHealthCheckDefaults();
        _ = builder.AddHttpClientDefaults();

        return builder;
    }
}