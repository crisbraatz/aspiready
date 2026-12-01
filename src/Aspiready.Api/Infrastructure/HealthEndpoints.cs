using Aspiready.Core.Infrastructure.Hosting;

using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace Aspiready.Api.Infrastructure;

internal static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        _ = endpoints.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains(HealthCheckHostingExtensions.LiveTag),
        }).ShortCircuit();

        _ = endpoints.MapHealthChecks("/health/ready").ShortCircuit();

        return endpoints;
    }
}