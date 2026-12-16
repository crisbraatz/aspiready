using Aspiready.Api.Features.Organizations.Workspace;
using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Notes;
using Aspiready.Core.Features.Notes.Writing.EditNote;
using Aspiready.Core.Features.Organizations.Workspace;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Aspiready.Api.Features.Notes.Writing.EditNote;

internal static class EditNoteEndpoint
{
    public static RouteGroupBuilder MapEditNote(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPut("{organizationId:guid}/notes/{noteId:guid}", Handle)
            .WithName("EditNote")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Edits a note.
    /// </summary>
    /// <remarks>
    /// Only the author of the note can edit it. The request carries the note <c>version</c> read from the note in the <c>If-Match</c> header; a missing or stale version is refused. A change that leaves the title and the text as they are returns the note without a new history entry. This is an example feature of the template.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="noteId">The identifier of the note.</param>
    /// <param name="request">The new title and text of the note.</param>
    /// <param name="ifMatch">The <c>version</c> of the note the page loaded, optionally in quotes.</param>
    /// <param name="workspace">The gate to the organization database.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The note was edited, or nothing changed. The body holds the note.</response>
    /// <response code="400">A field is not valid (codes <c>note.title.required</c>, <c>note.title.tooLong</c>, <c>note.title.invalid</c>, <c>note.body.tooLong</c>, <c>note.body.invalid</c>) or the antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is not the author of the note (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The organization does not exist, is not active or the account is not an active member (code <c>organization.notFound</c>), or the note does not exist in the organization (code <c>note.notFound</c>).</response>
    /// <response code="412">The version is missing or stale, or the note changed while the request ran (code <c>note.versionMismatch</c>).</response>
    /// <response code="429">Too many changes (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The organization database is not ready (code <c>organization.unavailable</c>) or the request limiter is unavailable (code <c>rateLimit.unavailable</c>). Nothing changed.</response>
    internal static async Task<Results<Ok<NoteResponse>, ProblemHttpResult>> Handle(
        Guid organizationId,
        Guid noteId,
        EditNoteRequest request,
        [FromHeader(Name = IfMatchHeader.Name)] string? ifMatch,
        OrganizationWorkspace workspace,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        uint? expectedVersion = IfMatchHeader.ParseVersion(ifMatch);

        OrganizationWorkspaceResult<NoteResult> result = await workspace
            .InvokeAsync<NoteResult>(session.AccountId, organizationId, member => new EditNoteCommand(member, noteId, request.Title ?? string.Empty, request.Body ?? string.Empty, expectedVersion), cancellationToken)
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