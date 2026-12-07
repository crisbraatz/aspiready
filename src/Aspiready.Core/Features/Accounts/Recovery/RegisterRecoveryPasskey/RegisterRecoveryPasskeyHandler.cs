using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Recovery.RegisterRecoveryPasskey;

public static class RegisterRecoveryPasskeyHandler
{
    public static async Task<RegisterRecoveryPasskeyResult> HandleAsync(
        RegisterRecoveryPasskeyCommand command,
        PlatformDbContext platform,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset now = timeProvider.GetStorableUtcNow();

        Guid? accountId = await RecoveryAccess
            .Live(platform, command.RecoveryId, command.StateVersion, now, RecoveryStage.SessionOpen)
            .Select(recovery => recovery.AccountId)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (accountId is null || accountId != command.AccountId)
        {
            return RegisterRecoveryPasskeyResult.Invalid;
        }

        byte[] credentialId = command.Passkey.CredentialId;
        bool isRegistered = await platform.UserPasskeys.AnyAsync(passkey => passkey.CredentialId == credentialId, cancellationToken).ConfigureAwait(false);

        if (isRegistered)
        {
            return RegisterRecoveryPasskeyResult.PasskeyRefused;
        }

        string challengeHash = command.ChallengeHash;
        string pending = JsonSerializer.Serialize(PendingRecoveryPasskey.From(command.Passkey));

        int stored = await RecoveryAccess
            .Live(platform, command.RecoveryId, command.StateVersion, now, RecoveryStage.SessionOpen)
            .Where(recovery => recovery.PasskeyChallengeHash == challengeHash)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(recovery => recovery.PasskeyChallengeHash, (string?)null)
                    .SetProperty(recovery => recovery.PendingPasskey, pending),
                cancellationToken)
            .ConfigureAwait(false);

        return stored == 1 ? RegisterRecoveryPasskeyResult.Registered : RegisterRecoveryPasskeyResult.PasskeyRefused;
    }
}