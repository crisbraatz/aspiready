using Aspiready.Core.Features.Accounts.Passkeys;
using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Core.Features.Accounts.SignIn.CreateSignInOptions;

public static class CreateSignInOptionsHandler
{
    public static void Handle(CreateSignInOptionsCommand command, PlatformDbContext platform, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);

        PasskeyChallenges.Issue(platform, PasskeyChallengeKind.SignIn, command.ChallengeHash, grantId: null, timeProvider.GetUtcNow());
    }
}