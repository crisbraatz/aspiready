using System.Security.Claims;

namespace Aspiready.Api.Infrastructure.RateLimiting;

internal sealed class SessionRateLimitAccountSource : IRateLimitAccountSource
{
    public Guid? Find(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        string? value = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);

        return Guid.TryParse(value, out Guid accountId) ? accountId : null;
    }
}