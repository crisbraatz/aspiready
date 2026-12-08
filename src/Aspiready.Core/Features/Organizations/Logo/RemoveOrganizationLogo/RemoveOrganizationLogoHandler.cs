using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Organizations.Logo.DeleteLogoObject;
using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Core.Features.Organizations.Logo.RemoveOrganizationLogo;

public static class RemoveOrganizationLogoHandler
{
    public static async Task<(RemoveOrganizationLogoOutcome, DeleteLogoObjectCommand?)> HandleAsync(
        RemoveOrganizationLogoCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        (OrganizationAdministration administration, Organization? organization) = await OrganizationAccess.LoadForAdministrationAsync(platform, command.AccountId, command.OrganizationId, cancellationToken).ConfigureAwait(false);

        if (administration == OrganizationAdministration.Forbidden)
        {
            return (RemoveOrganizationLogoOutcome.Forbidden, null);
        }

        if (organization is null)
        {
            return (RemoveOrganizationLogoOutcome.NotFound, null);
        }

        if (command.ExpectedVersion != organization.Version)
        {
            return (RemoveOrganizationLogoOutcome.VersionMismatch, null);
        }

        if (organization.LogoObjectId is not { } objectId)
        {
            return (RemoveOrganizationLogoOutcome.Removed, null);
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

        organization.LogoObjectId = null;
        organization.LogoContentType = null;

        _ = platform.AuditEntries.Add(AuditEntries.ByAccount(AuditActions.OrganizationLogoRemoved, organization.Id, organization.Id, command.AccountId, clientAddressHash, now));

        return (RemoveOrganizationLogoOutcome.Removed, new DeleteLogoObjectCommand(OrganizationLogo.ObjectKey(organization.Id, objectId)));
    }
}