namespace Aspiready.Api.Features.Organizations.Listing.ListMyOrganizations;

/// <summary>
/// An organization the signed-in account belongs to.
/// </summary>
/// <param name="OrganizationId">The identifier of the organization.</param>
/// <param name="Name">The organization name. It is null until the organization is configured.</param>
/// <param name="Status">Either <c>needsConfiguration</c>, <c>active</c> or <c>suspended</c>.</param>
/// <param name="LogoVersion">The version of the logo for <c>GET /api/organizations/{id}/logo?v=</c>. Null when the organization has no logo.</param>
/// <param name="NeedsConfiguration">Whether the organization still has to be configured.</param>
/// <param name="Ready">Whether the organization database is ready, so the configuration can be completed.</param>
/// <param name="Role">The role of the account in the organization, either <c>administrator</c> or <c>member</c>.</param>
internal sealed record MyOrganizationResponse(Guid OrganizationId, string? Name, string Status, Guid? LogoVersion, bool NeedsConfiguration, bool Ready, string Role);