using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Aspiready.Core.Features.Accounts.Sessions.ListSessions;

public static class ListSessionsHandler
{
    public const int MaxSessions = 100;

    public static async Task<ListSessionsResult> HandleAsync(
        ListSessionsQuery query,
        PlatformDbContext platform,
        IOptions<SessionOptions> sessionOptions,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(sessionOptions);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset now = timeProvider.GetUtcNow();
        DateTimeOffset idleCutoff = now - sessionOptions.Value.IdleTimeout;
        DateTimeOffset absoluteCutoff = now - sessionOptions.Value.AbsoluteLifetime;

        List<DeviceSessionSummary> sessions = await platform.DeviceSessions
            .AsNoTracking()
            .Where(session => session.AccountId == query.AccountId && session.LastUsedAt > idleCutoff && session.CreatedAt > absoluteCutoff)
            .OrderByDescending(session => session.Id == query.CurrentSessionId)
            .ThenByDescending(session => session.LastUsedAt)
            .ThenByDescending(session => session.Id)
            .Take(MaxSessions)
            .Select(session => new DeviceSessionSummary(session.Id, session.Browser, session.OperatingSystem, session.CreatedAt, session.LastUsedAt, session.Id == query.CurrentSessionId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new ListSessionsResult(sessions);
    }
}