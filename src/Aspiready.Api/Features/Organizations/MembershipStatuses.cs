using Aspiready.Core.Features.Organizations;

namespace Aspiready.Api.Features.Organizations;

internal static class MembershipStatuses
{
    public static string ToText(MembershipStatus status)
    {
        return status switch
        {
            MembershipStatus.Active => "active",
            MembershipStatus.Blocked => "blocked",
            MembershipStatus.Removed => "removed",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown membership status."),
        };
    }
}