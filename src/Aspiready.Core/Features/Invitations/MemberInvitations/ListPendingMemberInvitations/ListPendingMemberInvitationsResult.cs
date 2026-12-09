namespace Aspiready.Core.Features.Invitations.MemberInvitations.ListPendingMemberInvitations;

public sealed record ListPendingMemberInvitationsResult(MemberInvitationOutcome Outcome, IReadOnlyList<PendingMemberInvitation> Items, int Page, int Total)
{
    public static ListPendingMemberInvitationsResult Rejected(MemberInvitationOutcome outcome, int page)
    {
        return new ListPendingMemberInvitationsResult(outcome, [], page, Total: 0);
    }
}