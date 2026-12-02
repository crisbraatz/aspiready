using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Accounts.Sessions.EndOtherSessions;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Sessions.EndOtherSessions;

internal static class EndOtherSessionsEndpoint
{
    public static RouteGroupBuilder MapEndOtherSessions(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/sessions/end-others", Handle)
            .WithName("EndOtherSessions")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return group;
    }

    /// <summary>
    /// Ends every session of the signed-in account except the current one.
    /// </summary>
    /// <remarks>
    /// No grant is needed. The call succeeds and records an audit entry even when there is no other session.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The other sessions were ended.</response>
    /// <response code="400">The antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        await bus
            .InvokeAsync(new EndOtherSessionsCommand(session.AccountId, session.SessionId, httpContext.Connection.RemoteIpAddress?.ToString()), cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.NoContent();
    }
}