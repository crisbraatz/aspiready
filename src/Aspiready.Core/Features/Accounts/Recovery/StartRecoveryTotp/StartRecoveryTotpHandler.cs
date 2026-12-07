using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.Totp;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Aspiready.Core.Features.Accounts.Recovery.StartRecoveryTotp;

public static class StartRecoveryTotpHandler
{
    public static async Task<StartRecoveryTotpResult> HandleAsync(
        StartRecoveryTotpCommand command,
        PlatformDbContext platform,
        UserManager<Account> userManager,
        IDataProtectionProvider dataProtection,
        IOptions<TotpOptions> options,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(userManager);
        ArgumentNullException.ThrowIfNull(dataProtection);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset now = timeProvider.GetStorableUtcNow();

        AccountRecovery? recovery = await RecoveryAccess
            .Live(platform, command.RecoveryId, command.StateVersion, now, RecoveryStage.SessionOpen)
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        Account? account = recovery?.AccountId is { } accountId
            ? await FindActiveAccountAsync(platform, accountId, cancellationToken).ConfigureAwait(false)
            : null;

        if (recovery is null || account is null)
        {
            return StartRecoveryTotpResult.Invalid;
        }

        if (!recovery.TotpRequired)
        {
            return StartRecoveryTotpResult.NotRequired;
        }

        string key = userManager.GenerateNewAuthenticatorKey();
        string protectedKey = RecoveryPendingTotpKey.ProtectorFor(dataProtection, recovery.Id).Protect(key);

        int stored = await RecoveryAccess
            .Live(platform, command.RecoveryId, command.StateVersion, now, RecoveryStage.SessionOpen)
            .Where(candidate => candidate.TotpRequired)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(candidate => candidate.PendingTotpKey, protectedKey)
                    .SetProperty(candidate => candidate.TotpFailedAttempts, 0)
                    .SetProperty(candidate => candidate.TotpConfirmedAt, (DateTimeOffset?)null),
                cancellationToken)
            .ConfigureAwait(false);

        if (stored != 1)
        {
            return StartRecoveryTotpResult.Invalid;
        }

        TotpAuthenticatorContent content = TotpAuthenticatorContent.Create(options.Value.Issuer, account.Email!, key);

        return new StartRecoveryTotpResult(StartRecoveryTotpOutcome.Started, content.QrCode, content.ManualKey, content.Issuer, content.AccountLabel);
    }

    private static async Task<Account?> FindActiveAccountAsync(PlatformDbContext platform, Guid accountId, CancellationToken cancellationToken)
    {
        return await platform.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == accountId && candidate.Status == AccountStatus.Active, cancellationToken)
            .ConfigureAwait(false);
    }
}