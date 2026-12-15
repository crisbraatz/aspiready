using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Infrastructure.Identity;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Aspiready.Core.Features.Accounts.Maintenance.PurgeExpiredAuthenticationState;

public static partial class PurgeExpiredAuthenticationStateHandler
{
    public static readonly TimeSpan FinishedGrantRetention = TimeSpan.FromHours(1);

    public static async Task<PurgeExpiredAuthenticationStateResult> HandleAsync(
        PurgeExpiredAuthenticationStateCommand command,
        PlatformDbContext platform,
        IOptions<SessionOptions> sessionOptions,
        TimeProvider timeProvider,
        ILogger<PurgeExpiredAuthenticationStateCommand> logger,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(sessionOptions);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        DateTimeOffset now = timeProvider.GetUtcNow();
        SessionOptions sessions = sessionOptions.Value;
        DateTimeOffset idleCutoff = now - sessions.IdleTimeout;
        DateTimeOffset absoluteCutoff = now - sessions.AbsoluteLifetime;
        DateTimeOffset finishedGrantCutoff = now - FinishedGrantRetention;

        int endedSessions = await platform.DeviceSessions
            .Where(session => session.LastUsedAt <= idleCutoff || session.CreatedAt <= absoluteCutoff)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        int challenges = await platform.SignInChallenges
            .Where(challenge => challenge.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        int passkeyChallenges = await platform.PasskeyChallenges
            .Where(challenge => challenge.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        int grants = await platform.SensitiveOperationGrants
            .Where(grant => grant.ExpiresAt <= now || ((grant.State == GrantState.Consumed || grant.State == GrantState.Failed) && grant.CreatedAt <= finishedGrantCutoff))
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        int codeUses = await platform.TotpCodeUses
            .Where(use => use.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        int pendingKeys = await PurgeAbandonedAuthenticatorKeysAsync(platform, now, cancellationToken).ConfigureAwait(false);

        int recoveries = await platform.AccountRecoveries
            .Where(recovery => recovery.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        int emailChanges = await platform.AccountEmailChanges
            .Where(change => change.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        LogPurged(logger, endedSessions, challenges, passkeyChallenges, grants, codeUses, pendingKeys, recoveries, emailChanges);

        return new PurgeExpiredAuthenticationStateResult(endedSessions, challenges, passkeyChallenges, grants, codeUses, pendingKeys, recoveries, emailChanges);
    }

    private static async Task<int> PurgeAbandonedAuthenticatorKeysAsync(PlatformDbContext platform, DateTimeOffset now, CancellationToken cancellationToken)
    {
        return await platform.UserTokens
            .Where(token => token.LoginProvider == PlatformUserStore.AuthenticatorKeyLoginProvider && token.Name == PlatformUserStore.AuthenticatorKeyName)
            .Where(token => !platform.Users.Any(account => account.Id == token.UserId && account.TwoFactorEnabled))
            .Where(token => !platform.SensitiveOperationGrants.Any(grant =>
                grant.AccountId == token.UserId
                && grant.Action == SensitiveOperations.TotpEnable
                && grant.ExpiresAt > now
                && (grant.State == GrantState.Pending || grant.State == GrantState.PasskeyVerified || grant.State == GrantState.Granted)))
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Purged expired authentication state: {Sessions} sessions, {Challenges} sign-in challenges, {PasskeyChallenges} passkey challenges, {Grants} grants, {CodeUses} TOTP code uses, {PendingKeys} pending TOTP keys, {Recoveries} account recoveries, {EmailChanges} e-mail changes.")]
    private static partial void LogPurged(ILogger logger, int sessions, int challenges, int passkeyChallenges, int grants, int codeUses, int pendingKeys, int recoveries, int emailChanges);
}