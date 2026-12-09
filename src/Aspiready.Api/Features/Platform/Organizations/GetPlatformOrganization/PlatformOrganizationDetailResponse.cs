namespace Aspiready.Api.Features.Platform.Organizations.GetPlatformOrganization;

/// <summary>
/// An organization as the platform administrators see it, whatever its status.
/// </summary>
/// <param name="OrganizationId">The identifier of the organization.</param>
/// <param name="Name">The organization name. It is null until the name is set.</param>
/// <param name="Status">Either <c>preparing</c> (the database is not ready), <c>needsConfiguration</c>, <c>active</c> or <c>suspended</c>.</param>
/// <param name="ResponsibleEmail">The e-mail address the pending invitation was sent to. Null when no invitation is pending.</param>
/// <param name="InvitationManageable">Whether the invitation can be resent, changed or cancelled: the organization needs configuration and its invitation was not accepted.</param>
/// <param name="DatabaseName">The name of the organization database.</param>
/// <param name="LogoVersion">The version of the logo for <c>GET /api/organizations/{id}/logo?v=</c>. Null when the organization has no logo.</param>
/// <param name="CreatedAt">When the organization was created.</param>
/// <param name="Version">The version of the organization, to send in <c>If-Match</c> when suspending or reactivating it.</param>
internal sealed record PlatformOrganizationDetailResponse(
    Guid OrganizationId,
    string? Name,
    string Status,
    string? ResponsibleEmail,
    bool InvitationManageable,
    string DatabaseName,
    Guid? LogoVersion,
    DateTimeOffset CreatedAt,
    uint Version);