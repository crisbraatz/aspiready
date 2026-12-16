using Aspiready.Api.Features.Organizations.Workspace;
using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Notes;
using Aspiready.Core.Features.Notes.Writing.CreateNote;
using Aspiready.Core.Features.Organizations.Workspace;

using Microsoft.AspNetCore.Http.HttpResults;

namespace Aspiready.Api.Features.Notes.Writing.CreateNote;

internal static class CreateNoteEndpoint
{
    public static RouteGroupBuilder MapCreateNote(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("{organizationId:guid}/notes", Handle)
            .WithName("CreateNote")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Creates a note in an organization.
    /// </summary>
    /// <remarks>
    /// Any active member of an active organization can create notes. The note is stored in the organization's own database together with its history entry, and the account becomes its author. This is an example feature of the template.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="request">The title and the text of the note.</param>
    /// <param name="workspace">The gate to the organization database.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="201">The note was created. The <c>Location</c> header holds its address.</response>
    /// <response code="400">A field is not valid (codes <c>note.title.required</c>, <c>note.title.tooLong</c>, <c>note.title.invalid</c>, <c>note.body.tooLong</c>, <c>note.body.invalid</c>) or the antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="404">The organization does not exist, is not active or the account is not an active member (code <c>organization.notFound</c>).</response>
    /// <response code="429">Too many changes (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The organization database is not ready (code <c>organization.unavailable</c>) or the request limiter is unavailable (code <c>rateLimit.unavailable</c>). Nothing changed.</response>
    internal static async Task<Results<Created<NoteResponse>, ProblemHttpResult>> Handle(
        Guid organizationId,
        CreateNoteRequest request,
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

        OrganizationWorkspaceResult<NoteDetail> result = await workspace
            .InvokeAsync<NoteDetail>(session.AccountId, organizationId, member => new CreateNoteCommand(member, request.Title ?? string.Empty, request.Body ?? string.Empty), cancellationToken)
            .ConfigureAwait(false);

        return result.Outcome == OrganizationWorkspaceOutcome.Succeeded
            ? TypedResults.Created($"/api/organizations/{organizationId}/notes/{result.Value!.Id}", NoteResponses.ToResponse(result.Value))
            : OrganizationWorkspaceProblems.ToProblem(result.Outcome);
    }
}