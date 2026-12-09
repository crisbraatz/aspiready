namespace Aspiready.Api.Features.Platform.Accounts.ListPlatformAccountOrganizations;

/// <summary>
/// One page of the organizations of an account, ordered by name.
/// </summary>
/// <param name="Items">The organizations of the page.</param>
/// <param name="Page">The page number, starting at 1.</param>
/// <param name="PageSize">The number of organizations per page, always 20.</param>
/// <param name="Total">The number of organizations the account belongs to.</param>
internal sealed record PlatformAccountOrganizationsResponse(IReadOnlyList<PlatformAccountOrganizationResponse> Items, int Page, int PageSize, int Total);