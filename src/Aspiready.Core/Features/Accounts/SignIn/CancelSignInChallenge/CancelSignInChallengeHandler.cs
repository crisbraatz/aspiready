using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.SignIn.CancelSignInChallenge;

public static class CancelSignInChallengeHandler
{
    public static async Task HandleAsync(CancelSignInChallengeCommand command, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);

        _ = await platform.SignInChallenges
            .Where(challenge => challenge.Id == command.ChallengeId && challenge.AccountId == command.AccountId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}