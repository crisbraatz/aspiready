using Aspiready.Core.Features.Organizations;

namespace Aspiready.Core.Features.Accounts.Deletion;

public sealed record AccountDeletionBlocker(AccountDeletionBlockerKind Kind, Guid? OrganizationId, string? OrganizationName, OrganizationStatus? OrganizationStatus)
{
    public static AccountDeletionBlocker SolePlatformAdministrator { get; } = new(AccountDeletionBlockerKind.PlatformAdministrator, OrganizationId: null, OrganizationName: null, OrganizationStatus: null);
}