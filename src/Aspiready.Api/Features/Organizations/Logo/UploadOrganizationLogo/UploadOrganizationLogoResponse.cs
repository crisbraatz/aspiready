namespace Aspiready.Api.Features.Organizations.Logo.UploadOrganizationLogo;

/// <summary>
/// The stored logo.
/// </summary>
/// <param name="LogoVersion">The version for <c>GET /api/organizations/{id}/logo?v=</c>. It changes with every logo.</param>
internal sealed record UploadOrganizationLogoResponse(Guid LogoVersion);