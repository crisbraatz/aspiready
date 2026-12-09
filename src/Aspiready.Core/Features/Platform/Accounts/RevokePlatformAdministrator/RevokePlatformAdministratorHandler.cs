using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Platform.Accounts.Notifications.SendAccountAdministrationNotificationEmail;
using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Core.Features.Platform.Accounts.RevokePlatformAdministrator;

public static class RevokePlatformAdministratorHandler
{
    public static async Task<(PlatformAccountChangeResult, SendAccountAdministrationNotificationEmailCommand?)> HandleAsync(
        RevokePlatformAdministratorCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        PlatformAccountChangeRequest request = new(PlatformAccountChange.RevokeAdministrator, command.AccountId, command.TargetAccountId, command.ExpectedVersion, command.GrantId, command.ClientAddress);

        return await PlatformAccountChangeRules.ApplyAsync(request, platform, addressHasher, timeProvider, cancellationToken).ConfigureAwait(false);
    }
}