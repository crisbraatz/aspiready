using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Organizations.Configuration.ConfigureOrganization;

public static class ConfigureOrganizationHandler
{
    public static async Task<ConfigureOrganizationOutcome> HandleAsync(
        ConfigureOrganizationCommand command,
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
            return ConfigureOrganizationOutcome.Forbidden;
        }

        if (organization is null)
        {
            return ConfigureOrganizationOutcome.NotFound;
        }

        if (organization.Status != OrganizationStatus.NeedsConfiguration)
        {
            return ConfigureOrganizationOutcome.AlreadyConfigured;
        }

        bool ready = await platform.DatabaseLocations.AnyAsync(location => location.OrganizationId == organization.Id && location.LastMigratedAt != null, cancellationToken).ConfigureAwait(false);

        if (!ready)
        {
            return ConfigureOrganizationOutcome.Preparing;
        }

        bool taken = await platform.Organizations.AnyAsync(candidate => candidate.NormalizedName == normalizedName && candidate.Id != organization.Id, cancellationToken).ConfigureAwait(false);

        if (taken)
        {
            return ConfigureOrganizationOutcome.NameTaken;
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

        organization.Name = OrganizationName.Clean(command.Name);
        organization.NormalizedName = normalizedName;
        organization.Status = OrganizationStatus.Active;
        organization.ConfiguredAt = now;

        _ = platform.AuditEntries.Add(AuditEntries.ByAccount(AuditActions.OrganizationConfigured, organization.Id, organization.Id, command.AccountId, clientAddressHash, now));

        return ConfigureOrganizationOutcome.Configured;
    }
}