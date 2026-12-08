namespace Aspiready.Core.Features.Invitations.Acceptance.AcceptInvitation;

public sealed record AcceptInvitationResult(AcceptInvitationOutcome Outcome, Guid? AccountId, string? RecoveryKey, Guid? SessionId, string? SessionToken, Guid? OrganizationId)
{
    public static AcceptInvitationResult Invalid { get; } = new(AcceptInvitationOutcome.Invalid, AccountId: null, RecoveryKey: null, SessionId: null, SessionToken: null, OrganizationId: null);

    public static AcceptInvitationResult Expired { get; } = new(AcceptInvitationOutcome.Expired, AccountId: null, RecoveryKey: null, SessionId: null, SessionToken: null, OrganizationId: null);
}