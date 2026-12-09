namespace Aspiready.Api.Infrastructure.RateLimiting;

internal interface IRateLimitOrganizationSource
{
    Task<Guid?> FindAsync(HttpContext httpContext, CancellationToken cancellationToken);
}