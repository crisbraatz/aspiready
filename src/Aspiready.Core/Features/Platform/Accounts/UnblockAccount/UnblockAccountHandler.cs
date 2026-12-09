using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Platform.Accounts.Notifications.SendAccountAdministrationNotificationEmail;
using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Core.Features.Platform.Accounts.UnblockAccount;

public static class UnblockAccountHandler
{
    public static async Task<(PlatformAccountChangeResult, SendAccountAdministrationNotificationEmailCommand?)> HandleAsync(
        UnblockAccountCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        PlatformAccountChangeRequest request = new(PlatformAccountChange.Unblock, command.AccountId, command.TargetAccountId, command.ExpectedVersion, GrantId: null, command.ClientAddress);

        return await PlatformAccountChangeRules.ApplyAsync(request, platform, addressHasher, timeProvider, cancellationToken).ConfigureAwait(false);
    }
}