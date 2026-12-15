using Aspiready.Core.Features.Accounts;

namespace Aspiready.Api.Features.Platform.Accounts;

internal static class AccountStatuses
{
    public static string ToText(AccountStatus status)
    {
        return status switch
        {
            AccountStatus.Active => "active",
            AccountStatus.Blocked => "blocked",
            AccountStatus.Deleted => "deleted",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown account status."),
        };
    }
}