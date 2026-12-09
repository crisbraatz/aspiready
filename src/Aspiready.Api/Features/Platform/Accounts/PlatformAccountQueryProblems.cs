using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Platform.Accounts;

using Microsoft.AspNetCore.Http.HttpResults;

namespace Aspiready.Api.Features.Platform.Accounts;

internal static class PlatformAccountQueryProblems
{
    public static ProblemHttpResult ToProblem(PlatformAccountQueryOutcome outcome)
    {
        return outcome switch
        {
            PlatformAccountQueryOutcome.NotPlatformAdministrator => ApiProblems.Forbidden(),
            PlatformAccountQueryOutcome.NotFound => ApiProblems.AccountNotFound(),
            PlatformAccountQueryOutcome.Found => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A found account has no problem."),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown account query outcome."),
        };
    }
}