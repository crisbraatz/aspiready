using System.Security.Claims;

using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Api.Infrastructure.RateLimiting;

internal sealed class AdministratedOrganizationRateLimitSource : IRateLimitOrganizationSource
{
    private const string OrganizationIdRouteValue = "organizationId";

    public async Task<Guid?> FindAsync(HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        bool hasAccount = Guid.TryParse(httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), out Guid accountId);
        bool hasOrganization = Guid.TryParse(httpContext.GetRouteValue(OrganizationIdRouteValue)?.ToString(), out Guid organizationId);

        if (!hasAccount || !hasOrganization)
        {
            return null;
        }

        PlatformDbContext platform = httpContext.RequestServices.GetRequiredService<PlatformDbContext>();
        OrganizationAccessLevel level = await OrganizationAccess.ResolveForMembersAsync(platform, accountId, organizationId, cancellationToken).ConfigureAwait(false);

        return level == OrganizationAccessLevel.Administrator ? organizationId : null;
    }
}