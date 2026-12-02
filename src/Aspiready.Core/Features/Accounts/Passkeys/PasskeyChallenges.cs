using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Passkeys;

public static class PasskeyChallenges
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    public static void Issue(PlatformDbContext platform, PasskeyChallengeKind kind, string challengeHash, Guid? grantId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentException.ThrowIfNullOrEmpty(challengeHash);

        _ = platform.PasskeyChallenges.Add(new PasskeyChallenge
        {
            ChallengeHash = challengeHash,
            Kind = kind,
            GrantId = grantId,
            CreatedAt = now,
            ExpiresAt = now + Lifetime,
        });
    }

    public static async Task<bool> ConsumeAsync(PlatformDbContext platform, PasskeyChallengeKind kind, string challengeHash, Guid? grantId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentException.ThrowIfNullOrEmpty(challengeHash);

        int consumed = await platform.PasskeyChallenges
            .Where(challenge => challenge.ChallengeHash == challengeHash && challenge.Kind == kind && challenge.GrantId == grantId && challenge.ExpiresAt > now)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        return consumed == 1;
    }
}