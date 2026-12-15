using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Platform.Accounts;
using Aspiready.Core.Features.Platform.Accounts.GetPlatformAccount;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Platform.Accounts.GetPlatformAccount;

internal static class GetPlatformAccountEndpoint
{
    public static RouteGroupBuilder MapGetPlatformAccount(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("{accountId:guid}", Handle)
            .WithName("GetPlatformAccount")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    /// <summary>
    /// Gets an account.
    /// </summary>
    /// <remarks>
    /// Only platform administrators can read accounts. The detail holds the facts of the list plus whether the account is a platform administrator, the number of active sessions and the <c>version</c> to send in the <c>If-Match</c> header of the changes.
    /// The response is never stored by caches.
    /// </remarks>
    /// <param name="accountId">The identifier of the account.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The account.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is not an active platform administrator (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The account does not exist or was deleted (code <c>account.notFound</c>).</response>
    internal static async Task<Results<Ok<PlatformAccountDetailResponse>, ProblemHttpResult>> Handle(Guid accountId, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        GetPlatformAccountResult result = await bus.InvokeAsync<GetPlatformAccountResult>(new GetPlatformAccountQuery(session.AccountId, accountId), cancellationToken).ConfigureAwait(false);

        return result is { Outcome: PlatformAccountQueryOutcome.Found, Detail: { } detail }
            ? TypedResults.Ok(PlatformAccountDetailResponses.ToResponse(detail))
            : PlatformAccountQueryProblems.ToProblem(result.Outcome);
    }
}