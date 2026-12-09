using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Platform.Organizations;

using Microsoft.AspNetCore.Http.HttpResults;

namespace Aspiready.Api.Features.Platform.Organizations;

internal static class OrganizationStatusChangeProblems
{
    public static ProblemHttpResult ToProblem(OrganizationStatusChangeOutcome outcome)
    {
        return outcome switch
        {
            OrganizationStatusChangeOutcome.Forbidden => ApiProblems.Forbidden(),
            OrganizationStatusChangeOutcome.NotFound => ApiProblems.OrganizationNotFound(),
            OrganizationStatusChangeOutcome.VersionMismatch => ApiProblems.OrganizationVersionMismatch(),
            OrganizationStatusChangeOutcome.NotActive => ApiProblems.OrganizationNotActive(),
            OrganizationStatusChangeOutcome.NotSuspended => ApiProblems.OrganizationNotSuspended(),
            OrganizationStatusChangeOutcome.Succeeded => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful change has no problem."),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown organization status change outcome."),
        };
    }
}