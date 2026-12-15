using Aspiready.Api.Features.Organizations;
using Aspiready.Core.Features.Accounts.Deletion;

namespace Aspiready.Api.Features.Accounts.Deletion;

internal static class DeletionBlockerResponses
{
    public static DeletionBlockerResponse[] From(IEnumerable<AccountDeletionBlocker> blockers)
    {
        ArgumentNullException.ThrowIfNull(blockers);

        return [.. blockers.Select(From)];
    }

    private static DeletionBlockerResponse From(AccountDeletionBlocker blocker)
    {
        return new DeletionBlockerResponse(
            KindText(blocker.Kind),
            blocker.OrganizationId,
            blocker.OrganizationName,
            blocker.OrganizationStatus is { } status ? OrganizationStatuses.ToText(status) : null);
    }

    private static string KindText(AccountDeletionBlockerKind kind)
    {
        return kind switch
        {
            AccountDeletionBlockerKind.PlatformAdministrator => "platformAdministrator",
            AccountDeletionBlockerKind.OrganizationAdministrator => "organizationAdministrator",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown account deletion blocker."),
        };
    }
}