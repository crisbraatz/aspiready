using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Sessions.EndSession;

public static class EndSessionHandler
{
    public static async Task<EndSessionResult> HandleAsync(
        EndSessionCommand command,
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
        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

        int ended = await platform.DeviceSessions
            .Where(session => session.Id == command.SessionId && session.AccountId == command.AccountId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        if (ended == 0)
        {
            return new EndSessionResult(EndSessionOutcome.NotFound);
        }

        _ = platform.AuditEntries.Add(new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            ActorAccountId = command.AccountId,
            Action = AuditActions.SessionEnded,
            SubjectId = command.SessionId,
            ClientAddressHash = clientAddressHash,
        });

        return new EndSessionResult(EndSessionOutcome.Ended);
    }
}