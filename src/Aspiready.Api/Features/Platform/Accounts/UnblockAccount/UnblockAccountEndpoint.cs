using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Platform.Accounts;
using Aspiready.Core.Features.Platform.Accounts.UnblockAccount;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

using Wolverine;

namespace Aspiready.Api.Features.Platform.Accounts.UnblockAccount;

internal static class UnblockAccountEndpoint
{
    public static RouteGroupBuilder MapUnblockAccount(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapDelete("{accountId:guid}/block", Handle)
            .WithName("UnblockAccount")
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
    /// Unblocks a blocked account.
    /// </summary>
    /// <remarks>
    /// Only platform administrators can unblock. The request carries the account <c>version</c> in the <c>If-Match</c> header. The account can sign in again; no earlier session comes back, and memberships and roles are as they were. The person is notified by e-mail.
    /// </remarks>
    /// <param name="accountId">The identifier of the account.</param>
    /// <param name="ifMatch">The <c>version</c> of the account the page loaded, optionally in quotes.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The account was unblocked. The body holds the updated account.</response>
    /// <response code="400">The antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is not an active platform administrator (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The account does not exist or was deleted (code <c>account.notFound</c>).</response>
    /// <response code="409">The account is the caller (code <c>account.self</c>).</response>
    /// <response code="412">The version is missing or stale, or the account is not blocked (code <c>account.versionMismatch</c>).</response>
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

        UnblockAccountCommand command = new(session.AccountId, accountId, IfMatchHeader.ParseCounter(ifMatch), httpContext.Connection.RemoteIpAddress?.ToString());
        PlatformAccountChangeResult result = await bus.InvokeAsync<PlatformAccountChangeResult>(command, cancellationToken).ConfigureAwait(false);

        return result.Outcome == PlatformAccountChangeOutcome.Succeeded
            ? await PlatformAccountAfterChange.LoadAsync(bus, session.AccountId, accountId, cancellationToken).ConfigureAwait(false)
            : PlatformAccountChangeProblems.ToProblem(result.Outcome);
    }
}