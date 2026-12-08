namespace Aspiready.Api.Features.Invitations.Acceptance.JoinOrganization;

/// <summary>
/// The result of joining an organization.
/// </summary>
/// <param name="OrganizationId">The organization the account now administers. The client continues to its configuration.</param>
internal sealed record JoinOrganizationResponse(Guid OrganizationId);