using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Accounts.Notifications.SendSecurityNotificationEmail;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.RecoveryKey.RegenerateRecoveryKey;

public static class RegenerateRecoveryKeyHandler
{
    public static async Task<(RegenerateRecoveryKeyResult, SendSecurityNotificationEmailCommand?)> HandleAsync(
        RegenerateRecoveryKeyCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset now = timeProvider.GetUtcNow();

        await AccountRowLock.AcquireAsync(platform, command.AccountId, cancellationToken).ConfigureAwait(false);

        bool isActive = await platform.Users
            .AnyAsync(candidate => candidate.Id == command.AccountId && candidate.Status == AccountStatus.Active, cancellationToken)
            .ConfigureAwait(false);

        GrantRequirement requirement = GrantRequirement.ForAccount(command.AccountId, SensitiveOperations.RecoveryKeyRegenerate);

        if (!isActive || !await SensitiveOperationGrantConsumer.ConsumeAsync(platform, requirement, command.GrantId, now, cancellationToken).ConfigureAwait(false))
        {
            return (RegenerateRecoveryKeyResult.GrantInvalid, null);
        }

        GeneratedRecoveryKey key = RecoveryKeyGenerator.Generate();

        _ = await platform.AccountRecoveries
            .Where(candidate => candidate.AccountId == command.AccountId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        _ = await platform.Users
            .Where(candidate => candidate.Id == command.AccountId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(candidate => candidate.RecoveryKeyHash, key.Hash)
                    .SetProperty(candidate => candidate.RecoveryKeyCreatedAt, now)
                    .SetProperty(candidate => candidate.RecoveryKeyAcknowledgedAt, (DateTimeOffset?)null),
                cancellationToken)
            .ConfigureAwait(false);

        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

        _ = platform.AuditEntries.Add(new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            ActorAccountId = command.AccountId,
            Action = AuditActions.RecoveryKeyRegenerated,
            SubjectId = command.AccountId,
            ClientAddressHash = clientAddressHash,
        });

        RegenerateRecoveryKeyResult result = new(RegenerateRecoveryKeyOutcome.Regenerated, key.Value);
        SendSecurityNotificationEmailCommand notification = new(command.AccountId, SecurityNotificationKind.RecoveryKeyRegenerated, now);

        return (result, notification);
    }
}