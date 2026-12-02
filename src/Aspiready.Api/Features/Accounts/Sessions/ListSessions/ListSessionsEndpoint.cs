using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Accounts.Sessions.ListSessions;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Sessions.ListSessions;

internal static class ListSessionsEndpoint
{
    public static RouteGroupBuilder MapListSessions(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("/sessions", Handle)
            .WithName("ListSessions")
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return group;
    }

    /// <summary>
    /// Lists the active sessions of the signed-in account.
    /// </summary>
    /// <remarks>
    /// Sessions that passed their idle or absolute limit are not listed. The current session comes first, then the most recently used. At most 100 are returned.
    /// No address or location is recorded or returned.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The active sessions.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    internal static async Task<Results<Ok<DeviceSessionResponse[]>, ProblemHttpResult>> Handle(IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        ListSessionsResult result = await bus
            .InvokeAsync<ListSessionsResult>(new ListSessionsQuery(session.AccountId, session.SessionId), cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(result.Sessions
            .Select(summary => new DeviceSessionResponse(summary.Id, summary.Browser, summary.OperatingSystem, summary.CreatedAt, summary.LastUsedAt, summary.IsCurrent))
            .ToArray());
    }
}