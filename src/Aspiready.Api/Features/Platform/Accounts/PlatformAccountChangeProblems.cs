using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Platform.Accounts;

using Microsoft.AspNetCore.Http.HttpResults;

namespace Aspiready.Api.Features.Platform.Accounts;

internal static class PlatformAccountChangeProblems
{
    public static ProblemHttpResult ToProblem(PlatformAccountChangeOutcome outcome)
    {
        return outcome switch
        {
            PlatformAccountChangeOutcome.Forbidden => ApiProblems.Forbidden(),
            PlatformAccountChangeOutcome.GrantRequired => ApiProblems.GrantRequired(),
            PlatformAccountChangeOutcome.AccountNotFound => ApiProblems.AccountNotFound(),
            PlatformAccountChangeOutcome.VersionMismatch => ApiProblems.AccountVersionMismatch(),
            PlatformAccountChangeOutcome.Self => ApiProblems.AccountSelf(),
            PlatformAccountChangeOutcome.LastPlatformAdministrator => ApiProblems.AccountLastPlatformAdministrator(),
            PlatformAccountChangeOutcome.GrantInvalid => ApiProblems.GrantInvalid(),
            PlatformAccountChangeOutcome.Succeeded => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful change has no problem."),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown platform account change outcome."),
        };
    }
}