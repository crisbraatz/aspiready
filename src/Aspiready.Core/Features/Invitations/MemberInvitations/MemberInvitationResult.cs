namespace Aspiready.Core.Features.Invitations.MemberInvitations;

public sealed record MemberInvitationResult(MemberInvitationOutcome Outcome, Guid? InvitationId)
{
    public static MemberInvitationResult Rejected(MemberInvitationOutcome outcome)
    {
        return new MemberInvitationResult(outcome, InvitationId: null);
    }
}