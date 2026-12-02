using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.SignIn.GetSignInChallenge;

public static class GetSignInChallengeHandler
{
    public static async Task<GetSignInChallengeResult> HandleAsync(
        GetSignInChallengeQuery query,
        PlatformDbContext platform,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset now = timeProvider.GetUtcNow();

        SignInChallenge? challenge = await platform.SignInChallenges
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == query.ChallengeId && candidate.AccountId == query.AccountId, cancellationToken)
            .ConfigureAwait(false);

        bool isLive = challenge is not null && challenge.ExpiresAt > now && challenge.FailedAttempts < SignInChallenge.MaxFailedAttempts;

        return isLive
            ? new GetSignInChallengeResult(GetSignInChallengeOutcome.Found, SignInChallenge.MaxFailedAttempts - challenge!.FailedAttempts, challenge.ExpiresAt)
            : GetSignInChallengeResult.Invalid;
    }
}