namespace Aspiready.Api.Features.Platform.Organizations.ListPlatformOrganizationInvitations;

/// <summary>
/// A pending member invitation.
/// </summary>
/// <param name="InvitationId">The identifier of the invitation.</param>
/// <param name="Email">The e-mail address the invitation was sent to.</param>
/// <param name="Role">The role the person receives: <c>administrator</c> or <c>member</c>.</param>
/// <param name="SentAt">When the invitation e-mail was sent. Null until it is sent.</param>
/// <param name="ExpiresAt">When the invitation expires.</param>
/// <param name="Expired">Whether the invitation already expired and can no longer be accepted.</param>
internal sealed record PlatformOrganizationInvitationResponse(Guid InvitationId, string Email, string Role, DateTimeOffset? SentAt, DateTimeOffset ExpiresAt, bool Expired);