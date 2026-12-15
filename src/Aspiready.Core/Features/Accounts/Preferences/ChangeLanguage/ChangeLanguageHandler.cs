using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Preferences.ChangeLanguage;

public static class ChangeLanguageHandler
{
    public static async Task<ChangeLanguageOutcome> HandleAsync(
        ChangeLanguageCommand command,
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
            return ChangeLanguageOutcome.AccountNotFound;
        }

        DateTimeOffset now = timeProvider.GetStorableUtcNow();
        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

        _ = await platform.Users
            .Where(account => account.Id == command.AccountId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.Language, command.Language), cancellationToken)
            .ConfigureAwait(false);

        _ = platform.AuditEntries.Add(AuditEntries.ByPlatform(AuditActions.AccountLanguageChanged, command.AccountId, command.AccountId, clientAddressHash, now));

        return ChangeLanguageOutcome.Changed;
    }
}