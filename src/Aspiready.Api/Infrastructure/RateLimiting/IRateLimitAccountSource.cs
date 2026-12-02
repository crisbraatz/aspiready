namespace Aspiready.Api.Infrastructure.RateLimiting;

internal interface IRateLimitAccountSource
{
    Guid? Find(HttpContext httpContext);
}