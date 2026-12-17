using Scalar.AspNetCore;

namespace Aspiready.Api.Infrastructure;

internal static class ApiReferenceEndpoints
{
    private const string OpenApiRoutePattern = "/api/openapi/{documentName}.json";

    public static IEndpointRouteBuilder MapApiReference(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        IConfiguration configuration = endpoints.ServiceProvider.GetRequiredService<IConfiguration>();
        ApiReferenceOptions options = configuration.GetSection(ApiReferenceOptions.SectionName).Get<ApiReferenceOptions>() ?? new ApiReferenceOptions();

        if (!options.Enabled)
        {
            return endpoints;
        }

        _ = endpoints.MapOpenApi(OpenApiRoutePattern).DisableRateLimiting();
        _ = endpoints.MapScalarApiReference("/api/docs", scalar => scalar.WithOpenApiRoutePattern(OpenApiRoutePattern)).DisableRateLimiting();

        return endpoints;
    }
}