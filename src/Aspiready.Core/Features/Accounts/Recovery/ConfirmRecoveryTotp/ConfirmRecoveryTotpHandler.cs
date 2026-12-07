using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.Totp;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Recovery.ConfirmRecoveryTotp;

public static class ConfirmRecoveryTotpHandler
{
    public static async Task<ConfirmRecoveryTotpResult> HandleAsync(
        ConfirmRecoveryTotpCommand command,
        PlatformDbContext platform,
        TotpCodeVerifier verifier,
        IDataProtectionProvider dataProtection,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(verifier);
        ArgumentNullException.ThrowIfNull(dataProtection);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset now = timeProvider.GetStorableUtcNow();

        AccountRecovery? recovery = await RecoveryAccess
            .Live(platform, command.RecoveryId, command.StateVersion, now, RecoveryStage.SessionOpen)
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (recovery is null)
        {
            return ConfirmRecoveryTotpResult.Invalid;
        }

        if (!recovery.TotpRequired)
        {
            return ConfirmRecoveryTotpResult.NotRequired;
        }

        if (recovery.PendingTotpKey is null || recovery.TotpConfirmedAt is not null || recovery.AccountId is null)
        {
            return ConfirmRecoveryTotpResult.Invalid;
        }

        if (TotpCodeVerifier.Normalize(command.Code) is null)
        {
            return ConfirmRecoveryTotpResult.CodeMalformed;
        }

        int attempts = await ReserveAttemptAsync(platform, command, now, cancellationToken).ConfigureAwait(false);

        if (attempts == 0)
        {
            return ConfirmRecoveryTotpResult.Invalid;
        }

        Account? account = await platform.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == recovery.AccountId && candidate.Status == AccountStatus.Active, cancellationToken)
            .ConfigureAwait(false);

        string? pendingKey = RecoveryPendingTotpKey.TryUnprotect(dataProtection, recovery);

        TotpVerificationResult verification = account is not null && pendingKey is not null
            ? await verifier.VerifyPendingAsync(account, pendingKey, command.Code, now, cancellationToken).ConfigureAwait(false)
            : TotpVerificationResult.Rejected;

        return verification == TotpVerificationResult.Valid
            ? await ConfirmAsync(platform, command, recovery, now, cancellationToken).ConfigureAwait(false)
            : await RejectAsync(platform, command, attempts, now, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<int> ReserveAttemptAsync(PlatformDbContext platform, ConfirmRecoveryTotpCommand command, DateTimeOffset now, CancellationToken cancellationToken)
    {
        int maxAttempts = AccountRecovery.MaxFailedAttempts;
        string sessionStage = nameof(RecoveryStage.SessionOpen);

        List<int> reserved = await platform.Database
            .SqlQuery<int>($"""
                UPDATE "AccountRecoveries"
                SET "TotpFailedAttempts" = "TotpFailedAttempts" + 1
                WHERE "Id" = {command.RecoveryId}
                    AND "StateVersion" = {command.StateVersion}
                    AND "Stage" = {sessionStage}
                    AND "ExpiresAt" > {now}
                    AND "TotpRequired"
                    AND "PendingTotpKey" IS NOT NULL
                    AND "TotpConfirmedAt" IS NULL
                    AND "TotpFailedAttempts" < {maxAttempts}
                RETURNING "TotpFailedAttempts" AS "Value"
                """)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return reserved.SingleOrDefault();
    }

    private static async Task<ConfirmRecoveryTotpResult> ConfirmAsync(PlatformDbContext platform, ConfirmRecoveryTotpCommand command, AccountRecovery recovery, DateTimeOffset now, CancellationToken cancellationToken)
    {
        string? pendingKey = recovery.PendingTotpKey;

        int confirmed = await RecoveryAccess
            .Live(platform, command.RecoveryId, command.StateVersion, now, RecoveryStage.SessionOpen)
            .Where(candidate => candidate.PendingTotpKey == pendingKey && candidate.TotpConfirmedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.TotpConfirmedAt, now), cancellationToken)
            .ConfigureAwait(false);

        return confirmed == 1 ? ConfirmRecoveryTotpResult.Confirmed : ConfirmRecoveryTotpResult.Invalid;
    }

    private static async Task<ConfirmRecoveryTotpResult> RejectAsync(PlatformDbContext platform, ConfirmRecoveryTotpCommand command, int attempts, DateTimeOffset now, CancellationToken cancellationToken)
    {
        int attemptsRemaining = AccountRecovery.MaxFailedAttempts - attempts;

        if (attemptsRemaining <= 0)
        {
            _ = await RecoveryAccess
                .Live(platform, command.RecoveryId, command.StateVersion, now, RecoveryStage.SessionOpen)
                .ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.PendingTotpKey, (string?)null), cancellationToken)
                .ConfigureAwait(false);
        }

        return ConfirmRecoveryTotpResult.CodeInvalid(Math.Max(0, attemptsRemaining));
    }
}