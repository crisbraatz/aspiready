using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Organizations;

public static class MembershipLock
{
    public static async Task AcquireAsync(PlatformDbContext platform, Guid organizationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);

        _ = await platform.Database
            .ExecuteSqlAsync($"""SELECT 1 FROM "Memberships" WHERE "OrganizationId" = {organizationId} ORDER BY "AccountId" FOR UPDATE""", cancellationToken)
            .ConfigureAwait(false);
    }
}