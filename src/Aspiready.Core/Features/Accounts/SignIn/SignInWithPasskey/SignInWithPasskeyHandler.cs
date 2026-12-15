using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts.Passkeys;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.SignIn.SignInWithPasskey;

public static class SignInWithPasskeyHandler
{
    public static async Task<SignInWithPasskeyResult> HandleAsync(
        SignInWithPasskeyCommand command,
        PlatformDbContext platform,
        IUserPasskeyStore<Account> passkeyStore,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(passkeyStore);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset now = timeProvider.GetUtcNow();

        Account? account = await platform.Users
            .SingleOrDefaultAsync(candidate => candidate.Id == command.AccountId, cancellationToken)
            .ConfigureAwait(false);

        if (!CanSignIn(account, command.Passkey))
        {
            return SignInWithPasskeyResult.Failed;
        }

        bool claimed = await PasskeyChallenges.ConsumeAsync(platform, PasskeyChallengeKind.SignIn, command.ChallengeHash, grantId: null, now, cancellationToken).ConfigureAwait(false);

        if (!claimed)
        {
            return SignInWithPasskeyResult.Failed;
        }

        await passkeyStore.AddOrUpdatePasskeyAsync(account!, command.Passkey, cancellationToken).ConfigureAwait(false);

        return account!.TwoFactorEnabled
            ? RequireCode(platform, account, now)
            : await StartSessionAsync(command, platform, addressHasher, account, now, cancellationToken).ConfigureAwait(false);
    }

    private static bool CanSignIn(Account? account, UserPasskeyInfo passkey)
    {
        return account is { Status: AccountStatus.Active, EmailConfirmed: true } && passkey.IsUserVerified;
    }

    private static SignInWithPasskeyResult RequireCode(PlatformDbContext platform, Account account, DateTimeOffset now)
    {
        SignInChallenge challenge = new()
        {
            Id = Guid.CreateVersion7(now),
            AccountId = account.Id,
            CreatedAt = now,
            ExpiresAt = now + SignInChallenge.Lifetime,
        };

        _ = platform.SignInChallenges.Add(challenge);

        return new SignInWithPasskeyResult(SignInWithPasskeyOutcome.TotpRequired, account.Id, SessionId: null, SessionToken: null, challenge.Id, challenge.ExpiresAt, Language: null, Appearance: null);
    }

    private static async Task<SignInWithPasskeyResult> StartSessionAsync(
        SignInWithPasskeyCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        Account account,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);
        StartedDeviceSession session = DeviceSessionStarter.Start(platform, account, command.UserAgent, clientAddressHash, now);

        await DeviceSessionEnder.EndByTokenHashAsync(platform, command.PreviousSessionTokenHash, cancellationToken).ConfigureAwait(false);

        return new SignInWithPasskeyResult(SignInWithPasskeyOutcome.SignedIn, account.Id, session.SessionId, session.Token, ChallengeId: null, ChallengeExpiresAt: null, account.Language, account.Appearance);
    }
}