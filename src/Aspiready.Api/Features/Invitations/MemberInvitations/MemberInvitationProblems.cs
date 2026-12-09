using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Invitations.MemberInvitations;

using Microsoft.AspNetCore.Http.HttpResults;

namespace Aspiready.Api.Features.Invitations.MemberInvitations;

internal static class MemberInvitationProblems
{
    public static ProblemHttpResult ToProblem(MemberInvitationOutcome outcome)
    {
        return outcome switch
        {
            MemberInvitationOutcome.OrganizationNotFound => ApiProblems.OrganizationNotFound(),
            MemberInvitationOutcome.Forbidden => ApiProblems.Forbidden(),
            MemberInvitationOutcome.InvitationNotFound => ApiProblems.InvitationNotFound(),
            MemberInvitationOutcome.NotPending => ApiProblems.InvitationNotPending(),
            MemberInvitationOutcome.AlreadyPending => ApiProblems.InvitationAlreadyPending(),
            MemberInvitationOutcome.AlreadyMember => ApiProblems.MembershipAlreadyMember(),
            MemberInvitationOutcome.Succeeded => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful outcome is not a problem."),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown member invitation outcome."),
        };
    }
}