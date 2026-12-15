using System.Text.Json;

using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.Notifications.SendSecurityNotificationEmail;
using Aspiready.Core.Features.Accounts.RecoveryKey;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Recovery.CompleteRecovery;

public static class CompleteRecoveryHandler
{
    public static async Task<(CompleteRecoveryResult, SendSecurityNotificationEmailCommand?)> HandleAsync(
        CompleteRecoveryCommand command,
        PlatformDbContext platform,
        IUserPasskeyStore<Account> passkeyStore,
        IUserAuthenticatorKeyStore<Account> authenticatorKeyStore,
        IDataProtectionProvider dataProtection,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(passkeyStore);
        ArgumentNullException.ThrowIfNull(authenticatorKeyStore);
        ArgumentNullException.ThrowIfNull(dataProtection);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset now = timeProvider.GetStorableUtcNow();

        Target? target = await LockAndLoadAsync(platform, command, now, cancellationToken).ConfigureAwait(false);

        if (target is null)
        {
            return (CompleteRecoveryResult.Invalid, null);
        }

        Decision? decision = await DecideAsync(platform, dataProtection, target.Recovery, target.Account, cancellationToken).ConfigureAwait(false);

        if (decision is null)
        {
            return (CompleteRecoveryResult.Incomplete, null);
        }

        if (!await ConsumeRecoveriesAsync(platform, target, cancellationToken).ConfigureAwait(false))
        {
            return (CompleteRecoveryResult.Invalid, null);
        }

        Account account = target.Account;

        await ReplaceCredentialsAsync(platform, passkeyStore, authenticatorKeyStore, account, decision, cancellationToken).ConfigureAwait(false);
        GeneratedRecoveryKey recoveryKey = RotateRecoveryKey(account, now);

        await EndSessionsAsync(platform, account.Id, command.PreviousSessionTokenHash, cancellationToken).ConfigureAwait(false);

        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);
        StartedDeviceSession session = DeviceSessionStarter.Start(platform, account, command.UserAgent, clientAddressHash, now);

        _ = platform.AuditEntries.Add(new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            ActorAccountId = account.Id,
            Action = AuditActions.AccountRecovered,
            SubjectId = account.Id,
            ClientAddressHash = clientAddressHash,
        });

        return (
            new CompleteRecoveryResult(CompleteRecoveryOutcome.Completed, account.Id, recoveryKey.Value, session.SessionId, session.Token, account.Language, account.Appearance),
            new SendSecurityNotificationEmailCommand(account.Id, SecurityNotificationKind.AccountRecovered, now));
    }

    private static async Task<bool> ConsumeRecoveriesAsync(PlatformDbContext platform, Target target, CancellationToken cancellationToken)
    {
        int removed = await platform.AccountRecoveries
            .Where(candidate => candidate.Id == target.Recovery.Id && candidate.StateVersion == target.Recovery.StateVersion)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        if (removed != 1)
        {
            return false;
        }

        _ = await platform.AccountRecoveries
            .Where(candidate => candidate.AccountId == target.Account.Id)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        return true;
    }

    private static async Task<Target?> LockAndLoadAsync(PlatformDbContext platform, CompleteRecoveryCommand command, DateTimeOffset now, CancellationToken cancellationToken)
    {
        Guid? accountId = await LiveSessionRows(platform, command, now)
            .Select(recovery => recovery.AccountId)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (accountId is null)
        {
            return null;
        }

        await AccountRowLock.AcquireAsync(platform, accountId.Value, cancellationToken).ConfigureAwait(false);

        AccountRecovery? recovery = await LiveSessionRows(platform, command, now)
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        Account? account = recovery is null
            ? null
            : await platform.Users.SingleOrDefaultAsync(candidate => candidate.Id == accountId, cancellationToken).ConfigureAwait(false);

        return recovery is null || account is not { Status: AccountStatus.Active } ? null : new Target(recovery, account);
    }

    private static IQueryable<AccountRecovery> LiveSessionRows(PlatformDbContext platform, CompleteRecoveryCommand command, DateTimeOffset now)
    {
        return RecoveryAccess.Live(platform, command.RecoveryId, command.StateVersion, now, RecoveryStage.SessionOpen);
    }

    private static async Task<Decision?> DecideAsync(PlatformDbContext platform, IDataProtectionProvider dataProtection, AccountRecovery recovery, Account account, CancellationToken cancellationToken)
    {
        UserPasskeyInfo? passkey = ReadPasskey(recovery);
        string? totpKey = account.TwoFactorEnabled ? ReadConfirmedTotpKey(dataProtection, recovery) : null;
        bool totpMissing = account.TwoFactorEnabled && totpKey is null;

        if (passkey is null || totpMissing)
        {
            return null;
        }

        byte[] credentialId = passkey.CredentialId;
        bool ownedByAnotherAccount = await platform.UserPasskeys
            .AnyAsync(candidate => candidate.CredentialId == credentialId && candidate.UserId != account.Id, cancellationToken)
            .ConfigureAwait(false);

        return ownedByAnotherAccount ? null : new Decision(passkey, totpKey);
    }

    private static UserPasskeyInfo? ReadPasskey(AccountRecovery recovery)
    {
        if (recovery.PendingPasskey is null)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<PendingRecoveryPasskey>(recovery.PendingPasskey)?.ToPasskeyInfo();
        }
        catch (Exception exception) when (exception is JsonException or FormatException)
        {
            return null;
        }
    }

    private static string? ReadConfirmedTotpKey(IDataProtectionProvider dataProtection, AccountRecovery recovery)
    {
        return recovery.TotpConfirmedAt is null ? null : RecoveryPendingTotpKey.TryUnprotect(dataProtection, recovery);
    }

    private static async Task ReplaceCredentialsAsync(
        PlatformDbContext platform,
        IUserPasskeyStore<Account> passkeyStore,
        IUserAuthenticatorKeyStore<Account> authenticatorKeyStore,
        Account account,
        Decision decision,
        CancellationToken cancellationToken)
    {
        _ = await platform.UserPasskeys.Where(candidate => candidate.UserId == account.Id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await passkeyStore.AddOrUpdatePasskeyAsync(account, decision.Passkey, cancellationToken).ConfigureAwait(false);

        if (decision.TotpKey is not null)
        {
            await authenticatorKeyStore.SetAuthenticatorKeyAsync(account, decision.TotpKey, cancellationToken).ConfigureAwait(false);
        }
    }

    private static GeneratedRecoveryKey RotateRecoveryKey(Account account, DateTimeOffset now)
    {
        GeneratedRecoveryKey key = RecoveryKeyGenerator.Generate();

        account.RecoveryKeyHash = key.Hash;
        account.RecoveryKeyCreatedAt = now;
        account.RecoveryKeyAcknowledgedAt = null;
        account.SecurityStamp = Guid.NewGuid().ToString("N");
        account.ConcurrencyStamp = Guid.NewGuid().ToString("N");

        return key;
    }

    private static async Task EndSessionsAsync(PlatformDbContext platform, Guid accountId, string? previousSessionTokenHash, CancellationToken cancellationToken)
    {
        _ = await platform.DeviceSessions.Where(candidate => candidate.AccountId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        _ = await platform.SignInChallenges.Where(candidate => candidate.AccountId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        _ = await platform.SensitiveOperationGrants.Where(candidate => candidate.AccountId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        await DeviceSessionEnder.EndByTokenHashAsync(platform, previousSessionTokenHash, cancellationToken).ConfigureAwait(false);
    }

    private sealed record Target(AccountRecovery Recovery, Account Account);

    private sealed record Decision(UserPasskeyInfo Passkey, string? TotpKey);
}