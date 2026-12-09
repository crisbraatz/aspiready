using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Aspiready.Api.Infrastructure;

internal static class TelemetryExtensions
{
    private const string HealthPathPrefix = "/health";

    private const string UrlQueryTag = "url.query";

    public static WebApplicationBuilder AddApiTelemetry(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics => metrics.AddAspNetCoreInstrumentation())
            .WithTracing(tracing => tracing.AddAspNetCoreInstrumentation(options =>
            {
                options.Filter = context => !context.Request.Path.StartsWithSegments(HealthPathPrefix, StringComparison.OrdinalIgnoreCase);
                options.EnrichWithHttpRequest = (activity, _) => activity.SetTag(UrlQueryTag, value: null);
            }));

        return builder;
    }
}