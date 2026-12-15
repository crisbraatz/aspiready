using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Accounts.Totp;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.SignIn.VerifySignInCode;

public static class VerifySignInCodeHandler
{
    public static async Task<VerifySignInCodeResult> HandleAsync(
        VerifySignInCodeCommand command,
        PlatformDbContext platform,
        TotpCodeVerifier verifier,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(verifier);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset now = timeProvider.GetUtcNow();
        Account? account = await FindEligibleAccountAsync(command, platform, now, cancellationToken).ConfigureAwait(false);

        if (account is null)
        {
            await DeleteChallengeAsync(platform, command.ChallengeId, cancellationToken).ConfigureAwait(false);

            return VerifySignInCodeResult.ChallengeInvalid;
        }

        if (TotpCodeVerifier.Normalize(command.Code) is null)
        {
            return VerifySignInCodeResult.CodeMalformed;
        }

        int attempts = await ReserveAttemptAsync(platform, command.ChallengeId, cancellationToken).ConfigureAwait(false);

        if (attempts == 0)
        {
            await DeleteChallengeAsync(platform, command.ChallengeId, cancellationToken).ConfigureAwait(false);

            return VerifySignInCodeResult.ChallengeInvalid;
        }

        TotpVerificationResult verification = await verifier.VerifyAsync(account, command.Code, now, cancellationToken).ConfigureAwait(false);

        return verification == TotpVerificationResult.Valid
            ? await SignInAsync(command, platform, addressHasher, account, now, cancellationToken).ConfigureAwait(false)
            : await RejectAsync(platform, command.ChallengeId, attempts, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Account?> FindEligibleAccountAsync(VerifySignInCodeCommand command, PlatformDbContext platform, DateTimeOffset now, CancellationToken cancellationToken)
    {
        bool isLive = await platform.SignInChallenges
            .AnyAsync(
                challenge => challenge.Id == command.ChallengeId
                    && challenge.AccountId == command.AccountId
                    && challenge.ExpiresAt > now
                    && challenge.FailedAttempts < SignInChallenge.MaxFailedAttempts,
                cancellationToken)
            .ConfigureAwait(false);

        if (!isLive)
        {
            return null;
        }

        Account? account = await platform.Users
            .SingleOrDefaultAsync(candidate => candidate.Id == command.AccountId, cancellationToken)
            .ConfigureAwait(false);

        return account is { Status: AccountStatus.Active, EmailConfirmed: true, TwoFactorEnabled: true } ? account : null;
    }

    private static async Task<int> ReserveAttemptAsync(PlatformDbContext platform, Guid challengeId, CancellationToken cancellationToken)
    {
        int maxAttempts = SignInChallenge.MaxFailedAttempts;

        List<int> reserved = await platform.Database
            .SqlQuery<int>($"""
                UPDATE "SignInChallenges"
                SET "FailedAttempts" = "FailedAttempts" + 1
                WHERE "Id" = {challengeId} AND "FailedAttempts" < {maxAttempts}
                RETURNING "FailedAttempts" AS "Value"
                """)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return reserved.SingleOrDefault();
    }

    private static async Task<VerifySignInCodeResult> RejectAsync(PlatformDbContext platform, Guid challengeId, int attempts, CancellationToken cancellationToken)
    {
        int attemptsRemaining = SignInChallenge.MaxFailedAttempts - attempts;

        if (attemptsRemaining == 0)
        {
            await DeleteChallengeAsync(platform, challengeId, cancellationToken).ConfigureAwait(false);
        }

        return VerifySignInCodeResult.CodeInvalid(attemptsRemaining);
    }

    private static async Task<VerifySignInCodeResult> SignInAsync(
        VerifySignInCodeCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        Account account,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        int consumed = await platform.SignInChallenges
            .Where(challenge => challenge.Id == command.ChallengeId && challenge.ExpiresAt > now)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        if (consumed == 0)
        {
            return VerifySignInCodeResult.ChallengeInvalid;
        }

        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);
        StartedDeviceSession session = DeviceSessionStarter.Start(platform, account, command.UserAgent, clientAddressHash, now);

        await DeviceSessionEnder.EndByTokenHashAsync(platform, command.PreviousSessionTokenHash, cancellationToken).ConfigureAwait(false);

        return new VerifySignInCodeResult(VerifySignInCodeOutcome.SignedIn, AttemptsRemaining: 0, account.Id, session.SessionId, session.Token, account.Language, account.Appearance);
    }

    private static async Task DeleteChallengeAsync(PlatformDbContext platform, Guid challengeId, CancellationToken cancellationToken)
    {
        _ = await platform.SignInChallenges
            .Where(challenge => challenge.Id == challengeId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}