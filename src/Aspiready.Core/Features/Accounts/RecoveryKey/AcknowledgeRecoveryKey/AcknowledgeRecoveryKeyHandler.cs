using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.RecoveryKey.AcknowledgeRecoveryKey;

public static class AcknowledgeRecoveryKeyHandler
{
    public static async Task<AcknowledgeRecoveryKeyResult> HandleAsync(
        AcknowledgeRecoveryKeyCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        Account? account = await platform.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == command.AccountId, cancellationToken)
            .ConfigureAwait(false);

        if (account is null)
        {
            return new AcknowledgeRecoveryKeyResult(AcknowledgeRecoveryKeyOutcome.AccountNotFound);
        }

        if (account.RecoveryKeyAcknowledgedAt is not null)
        {
            return new AcknowledgeRecoveryKeyResult(AcknowledgeRecoveryKeyOutcome.AlreadyAcknowledged);
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

        int updated = await platform.Users
            .Where(candidate => candidate.Id == account.Id && candidate.RecoveryKeyAcknowledgedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.RecoveryKeyAcknowledgedAt, now), cancellationToken)
            .ConfigureAwait(false);

        if (updated == 0)
        {
            return new AcknowledgeRecoveryKeyResult(AcknowledgeRecoveryKeyOutcome.AlreadyAcknowledged);
        }

        _ = platform.AuditEntries.Add(new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            ActorAccountId = account.Id,
            Action = AuditActions.RecoveryKeyAcknowledged,
            SubjectId = account.Id,
            ClientAddressHash = clientAddressHash,
        });

        return new AcknowledgeRecoveryKeyResult(AcknowledgeRecoveryKeyOutcome.Acknowledged);
    }
}