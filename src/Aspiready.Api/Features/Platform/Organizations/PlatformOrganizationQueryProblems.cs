using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Platform.Organizations;

using Microsoft.AspNetCore.Http.HttpResults;

namespace Aspiready.Api.Features.Platform.Organizations;

internal static class PlatformOrganizationQueryProblems
{
    public static ProblemHttpResult ToProblem(PlatformOrganizationQueryOutcome outcome)
    {
        return outcome switch
        {
            PlatformOrganizationQueryOutcome.NotPlatformAdministrator => ApiProblems.Forbidden(),
            PlatformOrganizationQueryOutcome.NotFound => ApiProblems.OrganizationNotFound(),
            PlatformOrganizationQueryOutcome.Found => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A found organization has no problem."),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown organization query outcome."),
        };
    }
}