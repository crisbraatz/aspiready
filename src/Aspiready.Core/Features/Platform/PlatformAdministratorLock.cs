using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Platform;

public static class PlatformAdministratorLock
{
    public static async Task AcquireAsync(PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);

        _ = await platform.Database
            .ExecuteSqlAsync($"""SELECT 1 FROM "PlatformAdministrators" ORDER BY "AccountId" FOR UPDATE""", cancellationToken)
            .ConfigureAwait(false);
    }
}