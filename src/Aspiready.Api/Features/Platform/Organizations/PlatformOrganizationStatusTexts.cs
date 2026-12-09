using Aspiready.Core.Features.Platform.Organizations;

namespace Aspiready.Api.Features.Platform.Organizations;

internal static class PlatformOrganizationStatusTexts
{
    public static string ToText(PlatformOrganizationStatus status)
    {
        return status switch
        {
            PlatformOrganizationStatus.Preparing => "preparing",
            PlatformOrganizationStatus.NeedsConfiguration => "needsConfiguration",
            PlatformOrganizationStatus.Active => "active",
            PlatformOrganizationStatus.Suspended => "suspended",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown organization status."),
        };
    }
}