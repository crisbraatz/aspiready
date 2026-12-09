namespace Aspiready.Api.Infrastructure.RateLimiting;

internal static class RateLimitEndpointConventionExtensions
{
    public static TBuilder RequireRateLimit<TBuilder>(this TBuilder builder, string policy, RateLimitPartitions partitions = RateLimitPartitions.ClientAddress)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrEmpty(policy);

        return builder.AddEndpointFilterFactory((factoryContext, next) =>
        {
            RateLimitEndpointFilter filter = new(
                policy,
                partitions,
                factoryContext.ApplicationServices.GetRequiredService<ValkeyRateLimiter>(),
                [.. factoryContext.ApplicationServices.GetServices<IRateLimitAccountSource>()],
                factoryContext.ApplicationServices.GetRequiredService<IRateLimitOrganizationSource>(),
                factoryContext.ApplicationServices.GetRequiredService<ILogger<RateLimitEndpointFilter>>());

            return invocationContext => filter.InvokeAsync(invocationContext, next);
        });
    }
}