namespace Aspiready.Api.Features.Invitations.Acceptance.AcceptInstallerInvitation;

/// <summary>
/// The result of accepting the installer invitation.
/// </summary>
/// <param name="RecoveryKey">The recovery key in groups of four characters. It is shown once and only its hash is stored.</param>
internal sealed record AcceptInstallerInvitationResponse(string RecoveryKey);