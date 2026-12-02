namespace Aspiready.Core.Features.Invitations.Acceptance.AcceptInstallerInvitation;

public sealed record AcceptInstallerInvitationResult(AcceptInstallerInvitationOutcome Outcome, Guid? AccountId, string? RecoveryKey)
{
    public static AcceptInstallerInvitationResult Invalid { get; } = new(AcceptInstallerInvitationOutcome.Invalid, AccountId: null, RecoveryKey: null);

    public static AcceptInstallerInvitationResult Expired { get; } = new(AcceptInstallerInvitationOutcome.Expired, AccountId: null, RecoveryKey: null);
}