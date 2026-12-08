namespace Aspiready.Api.Features.Invitations.Acceptance.AcceptInvitation;

/// <summary>
/// The result of accepting an invitation.
/// </summary>
/// <param name="RecoveryKey">The recovery key in groups of four characters. It is shown once and only its hash is stored.</param>
/// <param name="OrganizationId">The organization the new account administers. The client continues to its configuration.</param>
internal sealed record AcceptInvitationResponse(string RecoveryKey, Guid OrganizationId);