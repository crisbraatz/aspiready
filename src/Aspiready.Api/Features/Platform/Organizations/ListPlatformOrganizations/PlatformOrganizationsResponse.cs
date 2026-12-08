namespace Aspiready.Api.Features.Platform.Organizations.ListPlatformOrganizations;

/// <summary>
/// One page of organizations, newest first.
/// </summary>
/// <param name="Items">The organizations of the page.</param>
/// <param name="Page">The page number, starting at 1.</param>
/// <param name="PageSize">The number of organizations per page, from 1 to 100.</param>
/// <param name="Total">The number of organizations of the installation.</param>
/// <param name="AllowMultiple">Whether the installation accepts more than one organization.</param>
internal sealed record PlatformOrganizationsResponse(IReadOnlyList<PlatformOrganizationResponse> Items, int Page, int PageSize, int Total, bool AllowMultiple);