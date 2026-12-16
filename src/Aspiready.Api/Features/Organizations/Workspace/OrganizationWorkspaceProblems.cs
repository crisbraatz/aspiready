using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Organizations.Workspace;

using Microsoft.AspNetCore.Http.HttpResults;

namespace Aspiready.Api.Features.Organizations.Workspace;

internal static class OrganizationWorkspaceProblems
{
    public static ProblemHttpResult ToProblem(OrganizationWorkspaceOutcome outcome)
    {
        return outcome switch
        {
            OrganizationWorkspaceOutcome.NotFound => ApiProblems.OrganizationNotFound(),
            OrganizationWorkspaceOutcome.Unavailable => ApiProblems.OrganizationUnavailable(),
            OrganizationWorkspaceOutcome.Succeeded => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful call has no problem."),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown workspace outcome."),
        };
    }
}