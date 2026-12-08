namespace Aspiready.Api.Features.Platform.Organizations.CreateOrganization;

/// <summary>
/// The created organization.
/// </summary>
/// <param name="OrganizationId">The identifier of the organization, which is preparing its database.</param>
internal sealed record CreateOrganizationResponse(Guid OrganizationId);