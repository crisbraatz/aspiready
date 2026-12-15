using System.Security.Claims;

using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Deletion.DeleteAccount;
using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Deletion.DeleteAccount;

internal static class DeleteAccountEndpoint
{
    public static RouteGroupBuilder MapDeleteAccount(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapDelete(string.Empty, Handle)
            .WithName("DeleteAccount")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Deletes the signed-in account for good.
    /// </summary>
    /// <remarks>
    /// Needs a ready grant for <c>account.delete</c> and the typed e-mail address of the account. It is immediate and cannot be undone: passkeys, authenticator, recovery key, sessions, pending e-mail change, photo, name and e-mail address are erased, the account leaves every organization and the address can be used again by a new account. What remains is an anonymous record that keeps the history (audit entries, who invited whom) consistent.
    /// The request is refused while the account is the only active platform administrator or the only active administrator of an organization; the answer lists the blockers. The check runs under the same locks as the role and platform changes, so two last administrators deleting at once cannot both succeed.
    /// The person receives a confirmation e-mail and the active administrators of the organizations the account belonged to receive a notice that a member deleted their account, without the name. The response clears the session cookie.
    /// </remarks>
    /// <param name="request">The grant and the typed e-mail address.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="antiforgery">Issues the anonymous antiforgery token.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The account was deleted and the session cookie cleared.</response>
    /// <response code="400">The typed e-mail address is empty or does not match the account (code <c>account.deletion.emailMismatch</c> on the field <c>email</c>) or the antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The grant is missing (code <c>grant.required</c>) or is unknown, expired, not ready, used, of another account or for another action (code <c>grant.invalid</c>). The grant is consumed only when nothing else refused the request.</response>
    /// <response code="409">The account is the only active platform administrator or the only active administrator of an organization (code <c>account.deletion.blocked</c>, with the <c>blockers</c> list).</response>
    /// <response code="429">Too many attempts (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>). Nothing changed.</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(
        [FromBody] DeleteAccountRequest request,
        IMessageBus bus,
        IAntiforgery antiforgery,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(antiforgery);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        if (request.GrantId is not { } grantId || grantId == Guid.Empty)
        {
            return ApiProblems.GrantRequired();
        }

        DeleteAccountCommand command = new(session.AccountId, grantId, request.Email?.Trim(), httpContext.Connection.RemoteIpAddress?.ToString());
        DeleteAccountResult result = await bus.InvokeAsync<DeleteAccountResult>(command, cancellationToken).ConfigureAwait(false);

        return result.Outcome switch
        {
            DeleteAccountOutcome.Deleted => EndSession(antiforgery, httpContext),
            DeleteAccountOutcome.AccountNotFound => ApiProblems.AuthenticationRequired(),
            DeleteAccountOutcome.EmailMismatch => ApiProblems.AccountDeletionEmailMismatch(),
            DeleteAccountOutcome.Blocked => ApiProblems.AccountDeletionBlocked(DeletionBlockerResponses.From(result.Blockers)),
            DeleteAccountOutcome.GrantInvalid => ApiProblems.GrantInvalid(),
            _ => throw new ArgumentOutOfRangeException(nameof(request), result.Outcome, "Unknown account deletion outcome."),
        };
    }

    private static NoContent EndSession(IAntiforgery antiforgery, HttpContext httpContext)
    {
        SessionCookie.Delete(httpContext.Response);
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity());
        AntiforgeryTokens.Issue(antiforgery, httpContext);

        return TypedResults.NoContent();
    }
}