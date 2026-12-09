using Aspiready.Core.Common.Time;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Aspiready.Core.Features.Accounts.Sessions;

public sealed class SessionAuthenticator(PlatformDbContext platform, IOptions<SessionOptions> options, TimeProvider timeProvider)
{
    public static readonly TimeSpan LastUsedWriteInterval = TimeSpan.FromMinutes(5);

    public async Task<AuthenticatedSession?> AuthenticateAsync(string tokenHash, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(tokenHash);

        DateTimeOffset now = timeProvider.GetStorableUtcNow();

        Candidate? candidate = await platform.DeviceSessions
            .AsNoTracking()
            .Where(session => session.TokenHash == tokenHash)
            .Join(platform.Users, session => session.AccountId, account => account.Id, (session, account) => new Candidate(session.Id, session.AccountId, session.CreatedAt, session.LastUsedAt, account.Status))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (candidate is null || !IsLive(candidate, now))
        {
            return null;
        }

        if (now - candidate.LastUsedAt > LastUsedWriteInterval)
        {
            _ = await platform.DeviceSessions
                .Where(session => session.Id == candidate.SessionId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.LastUsedAt, now), cancellationToken)
                .ConfigureAwait(false);

            _ = await platform.Users
                .Where(account => account.Id == candidate.AccountId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.LastAccessAt, now), cancellationToken)
                .ConfigureAwait(false);
        }

        return new AuthenticatedSession(candidate.SessionId, candidate.AccountId);
    }

    private bool IsLive(Candidate candidate, DateTimeOffset now)
    {
        SessionOptions settings = options.Value;

        return candidate.Status == AccountStatus.Active
            && now - candidate.LastUsedAt < settings.IdleTimeout
            && now - candidate.CreatedAt < settings.AbsoluteLifetime;
    }

    private sealed record Candidate(Guid SessionId, Guid AccountId, DateTimeOffset CreatedAt, DateTimeOffset LastUsedAt, AccountStatus Status);
}