using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Accounts.Sessions.EndSession;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Sessions.EndSession;

internal static class EndSessionEndpoint
{
    public static RouteGroupBuilder MapEndSession(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapDelete("/sessions/{sessionId:guid}", Handle)
            .WithName("EndSession")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    /// <summary>
    /// Ends one session of the signed-in account.
    /// </summary>
    /// <remarks>
    /// The session is deleted at once, so its next request answers 401. No grant is needed.
    /// A session id of another account and an unknown id answer the same 404 and change nothing.
    /// Ending the current session works too, but the client should use sign-out for that.
    /// </remarks>
    /// <param name="sessionId">The public id of the session, as listed by the sessions endpoint.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The session was ended.</response>
    /// <response code="400">The antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="404">The session does not exist for this account (code <c>session.notFound</c>).</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(Guid sessionId, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        EndSessionResult result = await bus
            .InvokeAsync<EndSessionResult>(new EndSessionCommand(session.AccountId, sessionId, httpContext.Connection.RemoteIpAddress?.ToString()), cancellationToken)
            .ConfigureAwait(false);

        return result.Outcome == EndSessionOutcome.Ended ? TypedResults.NoContent() : ApiProblems.SessionNotFound();
    }
}