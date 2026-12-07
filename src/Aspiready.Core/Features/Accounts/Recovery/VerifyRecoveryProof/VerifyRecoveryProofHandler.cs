using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.RecoveryKey;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Recovery.VerifyRecoveryProof;

public static class VerifyRecoveryProofHandler
{
    private static readonly string AbsentHash = TokenHasher.Hash("recovery-proof-absent");

    public static async Task<VerifyRecoveryProofResult> HandleAsync(
        VerifyRecoveryProofCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        string code = RecoveryCode.Normalize(command.Code) ?? throw new ArgumentException("The code format is not valid.", nameof(command));
        string key = RecoveryKeyGenerator.Normalize(command.RecoveryKey) ?? throw new ArgumentException("The recovery key format is not valid.", nameof(command));
        DateTimeOffset now = timeProvider.GetStorableUtcNow();

        int attempts = await ReserveAttemptAsync(platform, command, now, cancellationToken).ConfigureAwait(false);

        if (attempts == 0)
        {
            return VerifyRecoveryProofResult.Invalid;
        }

        AccountRecovery recovery = await platform.AccountRecoveries
            .AsNoTracking()
            .SingleAsync(candidate => candidate.Id == command.RecoveryId, cancellationToken)
            .ConfigureAwait(false);

        Account? account = recovery.AccountId is { } accountId
            ? await platform.Users.AsNoTracking().SingleOrDefaultAsync(candidate => candidate.Id == accountId, cancellationToken).ConfigureAwait(false)
            : null;

        bool codeMatches = TokenHasher.AreEqual(RecoveryCode.Hash(recovery.Id, code), recovery.CodeHash ?? AbsentHash);
        bool codeIsFresh = recovery.CodeIssuedAt is { } issuedAt && issuedAt + AccountRecovery.Lifetime > now;
        bool keyMatches = TokenHasher.AreEqual(TokenHasher.Hash(key), account?.RecoveryKeyHash ?? AbsentHash);
        bool isEligible = account is { Status: AccountStatus.Active, EmailConfirmed: true };

        return codeMatches & codeIsFresh & keyMatches & isEligible
            ? await OpenSessionAsync(command, platform, addressHasher, recovery, account!, now, cancellationToken).ConfigureAwait(false)
            : await RejectAsync(platform, recovery.Id, attempts, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<int> ReserveAttemptAsync(PlatformDbContext platform, VerifyRecoveryProofCommand command, DateTimeOffset now, CancellationToken cancellationToken)
    {
        int maxAttempts = AccountRecovery.MaxFailedAttempts;
        string proofStage = nameof(RecoveryStage.ProofPending);

        List<int> reserved = await platform.Database
            .SqlQuery<int>($"""
                UPDATE "AccountRecoveries"
                SET "FailedAttempts" = "FailedAttempts" + 1
                WHERE "Id" = {command.RecoveryId}
                    AND "StateVersion" = {command.StateVersion}
                    AND "Stage" = {proofStage}
                    AND "ExpiresAt" > {now}
                    AND "FailedAttempts" < {maxAttempts}
                RETURNING "FailedAttempts" AS "Value"
                """)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return reserved.SingleOrDefault();
    }

    private static async Task<VerifyRecoveryProofResult> RejectAsync(PlatformDbContext platform, Guid recoveryId, int attempts, CancellationToken cancellationToken)
    {
        int attemptsRemaining = AccountRecovery.MaxFailedAttempts - attempts;

        if (attemptsRemaining > 0)
        {
            return VerifyRecoveryProofResult.ProofInvalid(attemptsRemaining);
        }

        _ = await platform.AccountRecoveries
            .Where(recovery => recovery.Id == recoveryId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        return VerifyRecoveryProofResult.AttemptsExhausted;
    }

    private static async Task<VerifyRecoveryProofResult> OpenSessionAsync(
        VerifyRecoveryProofCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        AccountRecovery recovery,
        Account account,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        Guid stateVersion = Guid.NewGuid();
        DateTimeOffset expiresAt = now + AccountRecovery.Lifetime;
        bool totpRequired = account.TwoFactorEnabled;
        string? usedCodeHash = recovery.CodeHash;

        int opened = await platform.AccountRecoveries
            .Where(candidate => candidate.Id == recovery.Id
                && candidate.StateVersion == command.StateVersion
                && candidate.Stage == RecoveryStage.ProofPending
                && candidate.ExpiresAt > now
                && candidate.CodeHash == usedCodeHash)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(candidate => candidate.Stage, RecoveryStage.SessionOpen)
                    .SetProperty(candidate => candidate.StateVersion, stateVersion)
                    .SetProperty(candidate => candidate.CodeHash, (string?)null)
                    .SetProperty(candidate => candidate.CodeIssuedAt, (DateTimeOffset?)null)
                    .SetProperty(candidate => candidate.TotpRequired, totpRequired)
                    .SetProperty(candidate => candidate.ExpiresAt, expiresAt),
                cancellationToken)
            .ConfigureAwait(false);

        if (opened == 0)
        {
            return VerifyRecoveryProofResult.Invalid;
        }

        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

        _ = platform.AuditEntries.Add(new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            ActorAccountId = account.Id,
            Action = AuditActions.RecoveryProofAccepted,
            SubjectId = account.Id,
            ClientAddressHash = clientAddressHash,
        });

        return VerifyRecoveryProofResult.SessionOpened(recovery.Id, stateVersion, expiresAt, totpRequired);
    }
}