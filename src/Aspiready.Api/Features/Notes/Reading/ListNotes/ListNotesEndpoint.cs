using Aspiready.Api.Features.Organizations.Workspace;
using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Notes;
using Aspiready.Core.Features.Notes.Reading.ListNotes;
using Aspiready.Core.Features.Organizations.Workspace;

using Microsoft.AspNetCore.Http.HttpResults;

namespace Aspiready.Api.Features.Notes.Reading.ListNotes;

internal static class ListNotesEndpoint
{
    public static RouteGroupBuilder MapListNotes(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("{organizationId:guid}/notes", Handle)
            .WithName("ListNotes")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Lists the notes of an organization.
    /// </summary>
    /// <remarks>
    /// Every active member of an active organization can list its notes, 20 per page, the most recently edited first. The search matches the title by a case-insensitive contains. A page beyond the last returns the last page. This is an example feature of the template.
    /// The response is never stored by caches.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="search">The text to look for in the title, up to 120 characters.</param>
    /// <param name="page">The page number, starting at 1. Smaller values count as 1.</param>
    /// <param name="workspace">The gate to the organization database.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The requested page.</response>
    /// <response code="400">The search is longer than 120 characters (code <c>note.search.tooLong</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="404">The organization does not exist, is not active or the account is not an active member (code <c>organization.notFound</c>).</response>
    /// <response code="503">The organization database is not ready (code <c>organization.unavailable</c>).</response>
    internal static async Task<Results<Ok<NotesResponse>, ProblemHttpResult>> Handle(
        Guid organizationId,
        string? search,
        int? page,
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

        OrganizationWorkspaceResult<NotePage> result = await workspace
            .InvokeAsync<NotePage>(session.AccountId, organizationId, member => new ListNotesQuery(member, search ?? string.Empty, page ?? 1), cancellationToken)
            .ConfigureAwait(false);

        return result.Outcome == OrganizationWorkspaceOutcome.Succeeded
            ? TypedResults.Ok(NoteResponses.ToResponse(result.Value!))
            : OrganizationWorkspaceProblems.ToProblem(result.Outcome);
    }
}