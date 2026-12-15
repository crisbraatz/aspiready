using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Deletion.GetAccountDeletion;
using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Deletion.GetAccountDeletion;

internal static class GetAccountDeletionEndpoint
{
    public static RouteGroupBuilder MapGetAccountDeletion(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("/deletion", Handle)
            .WithName("GetAccountDeletion")
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return group;
    }

    /// <summary>
    /// Lists what stops the signed-in account from being deleted.
    /// </summary>
    /// <remarks>
    /// An account cannot be deleted while it is the only active platform administrator or the only active administrator of an organization, whatever the status of that organization (active, suspended or still needing configuration). Someone else has to take over first. The list is a preview: the deletion checks it again at the moment it runs.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The blockers, empty when the account can be deleted.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    internal static async Task<Results<Ok<AccountDeletionResponse>, ProblemHttpResult>> Handle(IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        GetAccountDeletionResult result = await bus.InvokeAsync<GetAccountDeletionResult>(new GetAccountDeletionQuery(session.AccountId), cancellationToken).ConfigureAwait(false);

        return result.Outcome == GetAccountDeletionOutcome.Found
            ? TypedResults.Ok(new AccountDeletionResponse(DeletionBlockerResponses.From(result.Blockers)))
            : ApiProblems.AuthenticationRequired();
    }
}