using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Platform.Accounts;
using Aspiready.Core.Features.Platform.Accounts.BlockAccount;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

using Wolverine;

namespace Aspiready.Api.Features.Platform.Accounts.BlockAccount;

internal static class BlockAccountEndpoint
{
    public static RouteGroupBuilder MapBlockAccount(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("{accountId:guid}/block", Handle)
            .WithName("BlockAccount")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Blocks an active account.
    /// </summary>
    /// <remarks>
    /// Only platform administrators can block. The request carries the account <c>version</c> read from the account detail in the <c>If-Match</c> header. Blocking ends every session of the account, its sign-in steps, recoveries and unused grants in the same transaction, so the next request of the person is unauthenticated. The person can no longer sign in or recover the account, and the refusal does not say that the account is blocked. Memberships and roles are kept. The person is notified by e-mail. A platform administrator cannot block themselves, and the last active platform administrator cannot be blocked.
    /// </remarks>
    /// <param name="accountId">The identifier of the account.</param>
    /// <param name="ifMatch">The <c>version</c> of the account the page loaded, optionally in quotes.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The account was blocked. The body holds the updated account.</response>
    /// <response code="400">The antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is not an active platform administrator (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The account does not exist or was deleted (code <c>account.notFound</c>).</response>
    /// <response code="409">The account is the caller (code <c>account.self</c>) or blocking it would leave the platform without an active administrator (code <c>account.lastPlatformAdministrator</c>).</response>
    /// <response code="412">The version is missing or stale, or the account is not active (code <c>account.versionMismatch</c>).</response>
    /// <response code="429">Too many changes (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>). Nothing changed.</response>
    internal static async Task<Results<Ok<PlatformAccountDetailResponse>, ProblemHttpResult>> Handle(
        Guid accountId,
        [FromHeader(Name = IfMatchHeader.Name)] string? ifMatch,
        IMessageBus bus,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        BlockAccountCommand command = new(session.AccountId, accountId, IfMatchHeader.ParseCounter(ifMatch), httpContext.Connection.RemoteIpAddress?.ToString());
        PlatformAccountChangeResult result = await bus.InvokeAsync<PlatformAccountChangeResult>(command, cancellationToken).ConfigureAwait(false);

        return result.Outcome == PlatformAccountChangeOutcome.Succeeded
            ? await PlatformAccountAfterChange.LoadAsync(bus, session.AccountId, accountId, cancellationToken).ConfigureAwait(false)
            : PlatformAccountChangeProblems.ToProblem(result.Outcome);
    }
}