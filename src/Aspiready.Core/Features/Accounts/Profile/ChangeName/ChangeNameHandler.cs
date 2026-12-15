using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Text;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Profile.ChangeName;

public static class ChangeNameHandler
{
    public static async Task<ChangeNameOutcome> HandleAsync(
        ChangeNameCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        await AccountRowLock.AcquireAsync(platform, command.AccountId, cancellationToken).ConfigureAwait(false);

        int? currentVersion = await platform.Users
            .AsNoTracking()
            .Where(account => account.Id == command.AccountId && account.Status == AccountStatus.Active)
            .Select(account => (int?)account.ProfileVersion)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (currentVersion is null)
        {
            return ChangeNameOutcome.AccountNotFound;
        }

        if (command.ExpectedVersion != currentVersion)
        {
            return ChangeNameOutcome.VersionMismatch;
        }

        DateTimeOffset now = timeProvider.GetStorableUtcNow();
        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);
        string name = Whitespace.Collapse(command.Name);

        _ = await platform.Users
            .Where(account => account.Id == command.AccountId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.Name, name)
                    .SetProperty(account => account.ProfileVersion, account => account.ProfileVersion + 1),
                cancellationToken)
            .ConfigureAwait(false);

        _ = platform.AuditEntries.Add(AuditEntries.ByPlatform(AuditActions.AccountRenamed, command.AccountId, command.AccountId, clientAddressHash, now));

        return ChangeNameOutcome.Changed;
    }
}