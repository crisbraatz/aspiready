using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Platform.Accounts;

internal static class PlatformAccountDetails
{
    public static async Task<PlatformAccountDetail?> LoadAsync(PlatformDbContext platform, SessionOptions sessions, DateTimeOffset now, Guid viewerAccountId, Guid accountId, CancellationToken cancellationToken)
    {
        DateTimeOffset idleCutoff = now - sessions.IdleTimeout;
        DateTimeOffset absoluteCutoff = now - sessions.AbsoluteLifetime;

        return await platform.Users
            .AsNoTracking()
            .Where(account => account.Id == accountId && account.Status != AccountStatus.Deleted)
            .Select(account => new PlatformAccountDetail(
                account.Id,
                account.Name,
                account.Email ?? string.Empty,
                account.Status,
                account.CreatedAt,
                account.LastAccessAt,
                platform.PlatformAdministrators.Any(administrator => administrator.AccountId == account.Id),
                platform.DeviceSessions.Count(session => session.AccountId == account.Id && session.LastUsedAt > idleCutoff && session.CreatedAt > absoluteCutoff),
                account.Id == viewerAccountId,
                account.AdministrationVersion,
                account.PhotoObjectId))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}