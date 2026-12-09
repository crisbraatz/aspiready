using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Organizations.Members;

using Microsoft.AspNetCore.Http.HttpResults;

namespace Aspiready.Api.Features.Organizations.Members;

internal static class MembershipChangeProblems
{
    public static ProblemHttpResult ToProblem(MembershipChangeOutcome outcome)
    {
        return outcome switch
        {
            MembershipChangeOutcome.OrganizationNotFound => ApiProblems.OrganizationNotFound(),
            MembershipChangeOutcome.Forbidden => ApiProblems.Forbidden(),
            MembershipChangeOutcome.MembershipNotFound => ApiProblems.MembershipNotFound(),
            MembershipChangeOutcome.VersionMismatch => ApiProblems.MembershipVersionMismatch(),
            MembershipChangeOutcome.Self => ApiProblems.MembershipSelf(),
            MembershipChangeOutcome.LastAdministrator => ApiProblems.MembershipLastAdministrator(),
            MembershipChangeOutcome.Succeeded => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful change has no problem."),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown membership change outcome."),
        };
    }
}