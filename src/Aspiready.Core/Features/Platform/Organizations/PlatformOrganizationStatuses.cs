using Aspiready.Core.Features.Organizations;

namespace Aspiready.Core.Features.Platform.Organizations;

public static class PlatformOrganizationStatuses
{
    public static PlatformOrganizationStatus From(OrganizationStatus status, bool databaseReady)
    {
        return (databaseReady, status) switch
        {
            (_, OrganizationStatus.Suspended) => PlatformOrganizationStatus.Suspended,
            (false, OrganizationStatus.NeedsConfiguration or OrganizationStatus.Active) => PlatformOrganizationStatus.Preparing,
            (true, OrganizationStatus.NeedsConfiguration) => PlatformOrganizationStatus.NeedsConfiguration,
            (true, OrganizationStatus.Active) => PlatformOrganizationStatus.Active,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown organization status."),
        };
    }
}