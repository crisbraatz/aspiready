using Aspiready.Core.Features.Organizations;

namespace Aspiready.Api.Features.Organizations;

internal static class OrganizationStatuses
{
    public static string ToText(OrganizationStatus status)
    {
        return status switch
        {
            OrganizationStatus.NeedsConfiguration => "needsConfiguration",
            OrganizationStatus.Active => "active",
            OrganizationStatus.Suspended => "suspended",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown organization status."),
        };
    }
}