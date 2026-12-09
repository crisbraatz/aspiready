using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Platform.Accounts.Notifications.SendAccountAdministrationNotificationEmail;
using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Core.Features.Platform.Accounts.GrantPlatformAdministrator;

public static class GrantPlatformAdministratorHandler
{
    public static async Task<(PlatformAccountChangeResult, SendAccountAdministrationNotificationEmailCommand?)> HandleAsync(
        GrantPlatformAdministratorCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        PlatformAccountChangeRequest request = new(PlatformAccountChange.GrantAdministrator, command.AccountId, command.TargetAccountId, command.ExpectedVersion, command.GrantId, command.ClientAddress);

        return await PlatformAccountChangeRules.ApplyAsync(request, platform, addressHasher, timeProvider, cancellationToken).ConfigureAwait(false);
    }
}