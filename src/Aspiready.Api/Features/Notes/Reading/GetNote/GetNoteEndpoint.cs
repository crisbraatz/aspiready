using Aspiready.Api.Features.Organizations.Workspace;
using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Notes;
using Aspiready.Core.Features.Notes.Reading.GetNote;
using Aspiready.Core.Features.Organizations.Workspace;

using Microsoft.AspNetCore.Http.HttpResults;

namespace Aspiready.Api.Features.Notes.Reading.GetNote;

internal static class GetNoteEndpoint
{
    public static RouteGroupBuilder MapGetNote(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("{organizationId:guid}/notes/{noteId:guid}", Handle)
            .WithName("GetNote")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Gets a note with its history.
    /// </summary>
    /// <remarks>
    /// Every active member of an active organization can read its notes. The response carries the row <c>version</c> to send in the <c>If-Match</c> header when editing, whether the caller can edit or delete the note, and the 20 most recent history entries. This is an example feature of the template.
    /// The response is never stored by caches.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="noteId">The identifier of the note.</param>
    /// <param name="workspace">The gate to the organization database.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The note.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="404">The organization does not exist, is not active or the account is not an active member (code <c>organization.notFound</c>), or the note does not exist in the organization (code <c>note.notFound</c>).</response>
    /// <response code="503">The organization database is not ready (code <c>organization.unavailable</c>).</response>
    internal static async Task<Results<Ok<NoteResponse>, ProblemHttpResult>> Handle(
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
            .InvokeAsync<NoteResult>(session.AccountId, organizationId, member => new GetNoteQuery(member, noteId), cancellationToken)
            .ConfigureAwait(false);

        if (result.Outcome != OrganizationWorkspaceOutcome.Succeeded)
        {
            return OrganizationWorkspaceProblems.ToProblem(result.Outcome);
        }

        NoteResult noteResult = result.Value!;

        return noteResult.Outcome == NoteOutcome.Succeeded
            ? TypedResults.Ok(NoteResponses.ToResponse(noteResult.Note!))
            : NoteProblems.ToProblem(noteResult.Outcome);
    }
}