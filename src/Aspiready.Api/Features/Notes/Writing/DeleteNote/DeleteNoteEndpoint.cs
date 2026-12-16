using Aspiready.Api.Features.Organizations.Workspace;
using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Notes;
using Aspiready.Core.Features.Notes.Writing.DeleteNote;
using Aspiready.Core.Features.Organizations.Workspace;

using Microsoft.AspNetCore.Http.HttpResults;

namespace Aspiready.Api.Features.Notes.Writing.DeleteNote;

internal static class DeleteNoteEndpoint
{
    public static RouteGroupBuilder MapDeleteNote(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapDelete("{organizationId:guid}/notes/{noteId:guid}", Handle)
            .WithName("DeleteNote")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Deletes a note.
    /// </summary>
    /// <remarks>
    /// The author of the note and the administrators of the organization can delete it. The note is removed for good and its history entry for the deletion keeps only identifiers. This is an example feature of the template.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="noteId">The identifier of the note.</param>
    /// <param name="workspace">The gate to the organization database.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The note was deleted.</response>
    /// <response code="400">The antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is neither the author of the note nor an administrator (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The organization does not exist, is not active or the account is not an active member (code <c>organization.notFound</c>), or the note does not exist in the organization (code <c>note.notFound</c>).</response>
    /// <response code="429">Too many changes (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The organization database is not ready (code <c>organization.unavailable</c>) or the request limiter is unavailable (code <c>rateLimit.unavailable</c>). Nothing changed.</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(
        Guid organizationId,
        Guid noteId,
        OrganizationWorkspace workspace,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        OrganizationWorkspaceResult<NoteResult> result = await workspace
            .InvokeAsync<NoteResult>(session.AccountId, organizationId, member => new DeleteNoteCommand(member, noteId), cancellationToken)
            .ConfigureAwait(false);

        if (result.Outcome != OrganizationWorkspaceOutcome.Succeeded)
        {
            return OrganizationWorkspaceProblems.ToProblem(result.Outcome);
        }

        NoteResult noteResult = result.Value!;

        return noteResult.Outcome == NoteOutcome.Succeeded
            ? TypedResults.NoContent()
            : NoteProblems.ToProblem(noteResult.Outcome);
    }
}