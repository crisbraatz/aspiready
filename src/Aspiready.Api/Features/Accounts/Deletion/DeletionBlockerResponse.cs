namespace Aspiready.Api.Features.Accounts.Deletion;

/// <summary>
/// Something that stops the signed-in account from being deleted until it is solved.
/// </summary>
/// <param name="Kind">Either <c>platformAdministrator</c> (the account is the only active platform administrator) or <c>organizationAdministrator</c> (the account is the only active administrator of an organization).</param>
/// <param name="OrganizationId">The organization, for <c>organizationAdministrator</c>. Otherwise null.</param>
/// <param name="OrganizationName">The organization name, for <c>organizationAdministrator</c>. Null otherwise and until the organization is configured.</param>
/// <param name="OrganizationStatus">Either <c>needsConfiguration</c>, <c>active</c> or <c>suspended</c>, for <c>organizationAdministrator</c>. Otherwise null.</param>
internal sealed record DeletionBlockerResponse(string Kind, Guid? OrganizationId, string? OrganizationName, string? OrganizationStatus);