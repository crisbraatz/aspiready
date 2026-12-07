using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts;

public static class AccountRowLock
{
    public static async Task AcquireAsync(PlatformDbContext platform, Guid accountId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);

        _ = await platform.Database
            .ExecuteSqlAsync($"""SELECT 1 FROM "AspNetUsers" WHERE "Id" = {accountId} FOR UPDATE""", cancellationToken)
            .ConfigureAwait(false);
    }
}