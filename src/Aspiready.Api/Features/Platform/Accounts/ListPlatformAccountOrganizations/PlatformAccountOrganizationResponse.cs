namespace Aspiready.Api.Features.Platform.Accounts.ListPlatformAccountOrganizations;

/// <summary>
/// An organization an account belongs to.
/// </summary>
/// <param name="OrganizationId">The identifier of the organization.</param>
/// <param name="Name">The organization name. It is null until the name is set.</param>
/// <param name="LogoVersion">The version of the logo for <c>GET /api/organizations/{id}/logo?v=</c>. Null when the organization has no logo.</param>
/// <param name="Role">Either <c>administrator</c> or <c>member</c>.</param>
/// <param name="MembershipStatus">Either <c>active</c> or <c>blocked</c>. Removed memberships are not listed.</param>
/// <param name="OrganizationStatus">Either <c>preparing</c>, <c>needsConfiguration</c>, <c>active</c> or <c>suspended</c>.</param>
internal sealed record PlatformAccountOrganizationResponse(Guid OrganizationId, string? Name, Guid? LogoVersion, string Role, string MembershipStatus, string OrganizationStatus);