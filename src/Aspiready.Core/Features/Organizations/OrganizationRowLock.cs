using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Organizations;

public static class OrganizationRowLock
{
    public static async Task AcquireAsync(PlatformDbContext platform, Guid organizationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);

        _ = await platform.Database
            .ExecuteSqlAsync($"""SELECT 1 FROM "Organizations" WHERE "Id" = {organizationId} FOR UPDATE""", cancellationToken)
            .ConfigureAwait(false);
    }
}