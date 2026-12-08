namespace Aspiready.Api.Features.Organizations.Details.GetOrganization;

/// <summary>
/// An organization as its administrators see it in Settings.
/// </summary>
/// <param name="OrganizationId">The identifier of the organization.</param>
/// <param name="Name">The organization name. It is null until the organization is configured.</param>
/// <param name="Status">Either <c>needsConfiguration</c>, <c>active</c> or <c>suspended</c>.</param>
/// <param name="Ready">Whether the organization database is ready, so the configuration can be completed.</param>
/// <param name="LogoVersion">The version of the logo for <c>GET /api/organizations/{id}/logo?v=</c>. Null when the organization has no logo.</param>
/// <param name="Version">The row version. Changes send it back in the <c>If-Match</c> header.</param>
internal sealed record OrganizationResponse(Guid OrganizationId, string? Name, string Status, bool Ready, Guid? LogoVersion, uint Version);