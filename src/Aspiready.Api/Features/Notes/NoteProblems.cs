using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Notes;

using Microsoft.AspNetCore.Http.HttpResults;

namespace Aspiready.Api.Features.Notes;

internal static class NoteProblems
{
    public static ProblemHttpResult ToProblem(NoteOutcome outcome)
    {
        return outcome switch
        {
            NoteOutcome.NotFound => ApiProblems.NoteNotFound(),
            NoteOutcome.Forbidden => ApiProblems.Forbidden(),
            NoteOutcome.VersionMismatch => ApiProblems.NoteVersionMismatch(),
            NoteOutcome.Succeeded => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful call has no problem."),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown note outcome."),
        };
    }
}