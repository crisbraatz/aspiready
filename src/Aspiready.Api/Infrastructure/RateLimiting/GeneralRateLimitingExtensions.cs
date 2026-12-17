namespace Aspiready.Api.Infrastructure.RateLimiting;

internal static class GeneralRateLimitingExtensions
{
    public static IApplicationBuilder UseGeneralRateLimits(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        return app.UseMiddleware<GeneralRateLimitMiddleware>();
    }
}