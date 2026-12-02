namespace Aspiready.Core.Features.Invitations.Acceptance.AcceptInstallerInvitation;

public sealed record AcceptInstallerInvitationResult(AcceptInstallerInvitationOutcome Outcome, Guid? AccountId, string? RecoveryKey, Guid? SessionId, string? SessionToken)
{
    public static AcceptInstallerInvitationResult Invalid { get; } = new(AcceptInstallerInvitationOutcome.Invalid, AccountId: null, RecoveryKey: null, SessionId: null, SessionToken: null);

    public static AcceptInstallerInvitationResult Expired { get; } = new(AcceptInstallerInvitationOutcome.Expired, AccountId: null, RecoveryKey: null, SessionId: null, SessionToken: null);
}