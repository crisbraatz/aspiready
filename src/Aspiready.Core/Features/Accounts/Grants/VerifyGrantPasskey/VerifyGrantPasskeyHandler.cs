using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts.Passkeys;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Grants.VerifyGrantPasskey;

public static class VerifyGrantPasskeyHandler
{
    public static async Task<VerifyGrantPasskeyResult> HandleAsync(
        VerifyGrantPasskeyCommand command,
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
        Account? account = await FindAccountOfPendingGrantAsync(command, platform, now, cancellationToken).ConfigureAwait(false);

        if (account is null)
        {
            return VerifyGrantPasskeyResult.Invalid;
        }

        bool accepted = IsAcceptable(command) && await PasskeyChallenges.ConsumeAsync(platform, PasskeyChallengeKind.Grant, command.ChallengeHash!, command.GrantId, now, cancellationToken).ConfigureAwait(false);

        if (!accepted)
        {
            await FailPendingGrantAsync(platform, command.GrantId, cancellationToken).ConfigureAwait(false);

            return VerifyGrantPasskeyResult.CeremonyFailed;
        }

        await passkeyStore.AddOrUpdatePasskeyAsync(account, command.Passkey!, cancellationToken).ConfigureAwait(false);

        return await AdvanceAsync(command, platform, addressHasher, account, now, cancellationToken).ConfigureAwait(false);
    }

    private static bool IsAcceptable(VerifyGrantPasskeyCommand command)
    {
        return command.Passkey is { IsUserVerified: true }
            && command.AssertedAccountId == command.AccountId
            && !string.IsNullOrEmpty(command.ChallengeHash);
    }

    private static async Task<Account?> FindAccountOfPendingGrantAsync(VerifyGrantPasskeyCommand command, PlatformDbContext platform, DateTimeOffset now, CancellationToken cancellationToken)
    {
        bool isPending = await platform.SensitiveOperationGrants
            .AnyAsync(
                grant => grant.Id == command.GrantId
                    && grant.AccountId == command.AccountId
                    && grant.State == GrantState.Pending
                    && grant.ExpiresAt > now,
                cancellationToken)
            .ConfigureAwait(false);

        if (!isPending)
        {
            return null;
        }

        Account? account = await platform.Users
            .SingleOrDefaultAsync(candidate => candidate.Id == command.AccountId, cancellationToken)
            .ConfigureAwait(false);

        return account is { Status: AccountStatus.Active } ? account : null;
    }

    private static async Task<VerifyGrantPasskeyResult> AdvanceAsync(
        VerifyGrantPasskeyCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        Account account,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        GrantState next = account.TwoFactorEnabled ? GrantState.PasskeyVerified : GrantState.Granted;

        int advanced = await platform.SensitiveOperationGrants
            .Where(grant => grant.Id == command.GrantId && grant.State == GrantState.Pending && grant.ExpiresAt > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(grant => grant.State, next), cancellationToken)
            .ConfigureAwait(false);

        if (advanced == 0)
        {
            return VerifyGrantPasskeyResult.Invalid;
        }

        if (next == GrantState.Granted)
        {
            string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

            _ = platform.AuditEntries.Add(new AuditEntry
            {
                Id = Guid.CreateVersion7(now),
                OccurredAt = now,
                ActorAccountId = account.Id,
                Action = AuditActions.SensitiveOperationGranted,
                SubjectId = command.GrantId,
                ClientAddressHash = clientAddressHash,
            });
        }

        return new VerifyGrantPasskeyResult(VerifyGrantPasskeyOutcome.Verified, account.TwoFactorEnabled);
    }

    private static async Task FailPendingGrantAsync(PlatformDbContext platform, Guid grantId, CancellationToken cancellationToken)
    {
        _ = await platform.SensitiveOperationGrants
            .Where(grant => grant.Id == grantId && grant.State == GrantState.Pending)
            .ExecuteUpdateAsync(setters => setters.SetProperty(grant => grant.State, GrantState.Failed), cancellationToken)
            .ConfigureAwait(false);
    }
}