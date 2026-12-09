using Aspiready.Core.Common.Security;
using Aspiready.Core.Infrastructure.Persistence;

using Wolverine;

namespace Aspiready.Core.Features.Platform.Organizations.ReactivateOrganization;

public static class ReactivateOrganizationHandler
{
    public static async Task<(OrganizationStatusChangeResult, OutgoingMessages)> HandleAsync(
        ReactivateOrganizationCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        OrganizationStatusChangeRequest request = new(OrganizationStatusChange.Reactivate, command.AccountId, command.OrganizationId, command.ExpectedVersion, command.ClientAddress);

        return await OrganizationStatusChangeRules.ApplyAsync(request, platform, addressHasher, timeProvider, cancellationToken).ConfigureAwait(false);
    }
}