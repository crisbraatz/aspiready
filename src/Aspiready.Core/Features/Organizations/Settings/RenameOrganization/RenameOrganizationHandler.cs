using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Organizations.Settings.RenameOrganization;

public static class RenameOrganizationHandler
{
    public static async Task<RenameOrganizationOutcome> HandleAsync(
        RenameOrganizationCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        string normalizedName = OrganizationName.Normalize(command.Name);

        (OrganizationAdministration administration, Organization? organization) = await OrganizationAccess.LoadForAdministrationAsync(platform, command.AccountId, command.OrganizationId, cancellationToken).ConfigureAwait(false);

        if (administration == OrganizationAdministration.Forbidden)
        {
            return RenameOrganizationOutcome.Forbidden;
        }

        if (organization is null)
        {
            return RenameOrganizationOutcome.NotFound;
        }

        if (command.ExpectedVersion != organization.Version)
        {
            return RenameOrganizationOutcome.VersionMismatch;
        }

        bool taken = await platform.Organizations.AnyAsync(candidate => candidate.NormalizedName == normalizedName && candidate.Id != organization.Id, cancellationToken).ConfigureAwait(false);

        if (taken)
        {
            return RenameOrganizationOutcome.NameTaken;
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

        organization.Name = OrganizationName.Clean(command.Name);
        organization.NormalizedName = normalizedName;

        _ = platform.AuditEntries.Add(AuditEntries.ByAccount(AuditActions.OrganizationRenamed, organization.Id, organization.Id, command.AccountId, clientAddressHash, now));

        return RenameOrganizationOutcome.Renamed;
    }
}