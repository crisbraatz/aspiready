using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Preferences.ChangeAppearance;

public static class ChangeAppearanceHandler
{
    public static async Task<ChangeAppearanceOutcome> HandleAsync(
        ChangeAppearanceCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        bool exists = await platform.Users
            .AsNoTracking()
            .AnyAsync(account => account.Id == command.AccountId && account.Status == AccountStatus.Active, cancellationToken)
            .ConfigureAwait(false);

        if (!exists)
        {
            return ChangeAppearanceOutcome.AccountNotFound;
        }

        DateTimeOffset now = timeProvider.GetStorableUtcNow();
        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);
        AccountAppearance appearance = Enum.Parse<AccountAppearance>(command.Appearance);

        _ = await platform.Users
            .Where(account => account.Id == command.AccountId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.Appearance, appearance), cancellationToken)
            .ConfigureAwait(false);

        _ = platform.AuditEntries.Add(AuditEntries.ByPlatform(AuditActions.AccountAppearanceChanged, command.AccountId, command.AccountId, clientAddressHash, now));

        return ChangeAppearanceOutcome.Changed;
    }
}