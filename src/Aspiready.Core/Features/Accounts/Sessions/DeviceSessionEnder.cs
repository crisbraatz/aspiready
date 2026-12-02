using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Sessions;

public static class DeviceSessionEnder
{
    public static async Task EndByTokenHashAsync(PlatformDbContext platform, string? tokenHash, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);

        if (tokenHash is null)
        {
            return;
        }

        _ = await platform.DeviceSessions
            .Where(session => session.TokenHash == tokenHash)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}