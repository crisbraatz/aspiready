using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Aspiready.Api.Infrastructure;

internal static class TelemetryExtensions
{
    private const string HealthPathPrefix = "/health";

    public static WebApplicationBuilder AddApiTelemetry(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics => metrics.AddAspNetCoreInstrumentation())
            .WithTracing(tracing => tracing.AddAspNetCoreInstrumentation(options =>
                options.Filter = context => !context.Request.Path.StartsWithSegments(HealthPathPrefix, StringComparison.OrdinalIgnoreCase)));

        return builder;
    }
}