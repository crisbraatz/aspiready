namespace Aspiready.Api.Features.Organizations.Listing.ListMyOrganizations;

/// <summary>
/// The organizations the signed-in account administers.
/// </summary>
/// <param name="Items">The organizations, oldest first.</param>
internal sealed record MyOrganizationsResponse(MyOrganizationResponse[] Items);