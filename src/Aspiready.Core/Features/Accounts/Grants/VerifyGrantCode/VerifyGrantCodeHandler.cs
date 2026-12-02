using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts.Totp;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Grants.VerifyGrantCode;

public static class VerifyGrantCodeHandler
{
    public static async Task<VerifyGrantCodeResult> HandleAsync(
        VerifyGrantCodeCommand command,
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
        Account? account = await FindAccountOfVerifiedGrantAsync(command, platform, now, cancellationToken).ConfigureAwait(false);

        if (account is null)
        {
            return VerifyGrantCodeResult.Invalid;
        }

        if (TotpCodeVerifier.Normalize(command.Code) is null)
        {
            return VerifyGrantCodeResult.CodeMalformed;
        }

        int attempts = await ReserveAttemptAsync(platform, command.GrantId, cancellationToken).ConfigureAwait(false);

        if (attempts == 0)
        {
            return VerifyGrantCodeResult.Invalid;
        }

        TotpVerificationResult verification = await verifier.VerifyAsync(account, command.Code, now, cancellationToken).ConfigureAwait(false);

        return verification == TotpVerificationResult.Valid
            ? await GrantAsync(command, platform, addressHasher, account, now, cancellationToken).ConfigureAwait(false)
            : await RejectAsync(platform, command.GrantId, attempts, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Account?> FindAccountOfVerifiedGrantAsync(VerifyGrantCodeCommand command, PlatformDbContext platform, DateTimeOffset now, CancellationToken cancellationToken)
    {
        bool isAwaitingCode = await platform.SensitiveOperationGrants
            .AnyAsync(
                grant => grant.Id == command.GrantId
                    && grant.AccountId == command.AccountId
                    && grant.State == GrantState.PasskeyVerified
                    && grant.ExpiresAt > now
                    && grant.FailedAttempts < SensitiveOperationGrant.MaxFailedAttempts,
                cancellationToken)
            .ConfigureAwait(false);

        if (!isAwaitingCode)
        {
            return null;
        }

        Account? account = await platform.Users
            .SingleOrDefaultAsync(candidate => candidate.Id == command.AccountId, cancellationToken)
            .ConfigureAwait(false);

        return account is { Status: AccountStatus.Active, TwoFactorEnabled: true } ? account : null;
    }

    private static async Task<int> ReserveAttemptAsync(PlatformDbContext platform, Guid grantId, CancellationToken cancellationToken)
    {
        int maxAttempts = SensitiveOperationGrant.MaxFailedAttempts;
        string awaitingCode = nameof(GrantState.PasskeyVerified);

        List<int> reserved = await platform.Database
            .SqlQuery<int>($"""
                UPDATE "SensitiveOperationGrants"
                SET "FailedAttempts" = "FailedAttempts" + 1
                WHERE "Id" = {grantId} AND "State" = {awaitingCode} AND "FailedAttempts" < {maxAttempts}
                RETURNING "FailedAttempts" AS "Value"
                """)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return reserved.SingleOrDefault();
    }

    private static async Task<VerifyGrantCodeResult> RejectAsync(PlatformDbContext platform, Guid grantId, int attempts, CancellationToken cancellationToken)
    {
        int attemptsRemaining = SensitiveOperationGrant.MaxFailedAttempts - attempts;

        if (attemptsRemaining == 0)
        {
            _ = await platform.SensitiveOperationGrants
                .Where(grant => grant.Id == grantId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(grant => grant.State, GrantState.Failed), cancellationToken)
                .ConfigureAwait(false);
        }

        return VerifyGrantCodeResult.CodeInvalid(attemptsRemaining);
    }

    private static async Task<VerifyGrantCodeResult> GrantAsync(
        VerifyGrantCodeCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        Account account,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        int granted = await platform.SensitiveOperationGrants
            .Where(grant => grant.Id == command.GrantId && grant.State == GrantState.PasskeyVerified && grant.ExpiresAt > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(grant => grant.State, GrantState.Granted), cancellationToken)
            .ConfigureAwait(false);

        if (granted == 0)
        {
            return VerifyGrantCodeResult.Invalid;
        }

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

        return VerifyGrantCodeResult.Granted;
    }
}