using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Sessions.EndOtherSessions;

public static class EndOtherSessionsHandler
{
    public static async Task HandleAsync(
        EndOtherSessionsCommand command,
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

        _ = await platform.DeviceSessions
            .Where(session => session.AccountId == command.AccountId && session.Id != command.CurrentSessionId)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        _ = platform.AuditEntries.Add(new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            ActorAccountId = command.AccountId,
            Action = AuditActions.OtherSessionsEnded,
            SubjectId = command.AccountId,
            ClientAddressHash = clientAddressHash,
        });
    }
}