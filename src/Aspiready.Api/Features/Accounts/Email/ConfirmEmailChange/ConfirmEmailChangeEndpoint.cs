using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Email.ConfirmEmailChange;
using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Email.ConfirmEmailChange;

internal static class ConfirmEmailChangeEndpoint
{
    public static RouteGroupBuilder MapConfirmEmailChange(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/email-change/confirmation", Handle)
            .WithName("ConfirmEmailChange")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Confirms the new e-mail address with the code sent to it.
    /// </summary>
    /// <remarks>
    /// A missing, expired, wrong, replaced or already used code, and a request whose address already has an account, all answer the same <c>emailChange.codeInvalid</c>. At most five wrong codes are allowed per request; the fifth deletes it.
    /// Success changes the e-mail address and the sign-in name of the account and keeps every session, passkey, authenticator, recovery key and membership. Recoveries in progress end, and the previous address receives a notice. Values that are not six digits are rejected with a field error and do not count as an attempt.
    /// </remarks>
    /// <param name="request">The code.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The e-mail address was changed.</response>
    /// <response code="400">The code is not valid (code <c>emailChange.codeInvalid</c>) or the antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="409">The address was taken by another account in the meantime (code <c>emailChange.unavailable</c>).</response>
    /// <response code="429">Too many attempts (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(ConfirmEmailChangeRequest request, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        ConfirmEmailChangeCommand command = new(session.AccountId, request.Code, httpContext.Connection.RemoteIpAddress?.ToString());
        ConfirmEmailChangeOutcome outcome = await bus.InvokeAsync<ConfirmEmailChangeOutcome>(command, cancellationToken).ConfigureAwait(false);

        return outcome switch
        {
            ConfirmEmailChangeOutcome.Confirmed => TypedResults.NoContent(),
            ConfirmEmailChangeOutcome.CodeInvalid => ApiProblems.EmailChangeCodeInvalid(),
            ConfirmEmailChangeOutcome.Unavailable => ApiProblems.EmailChangeUnavailable(),
            _ => throw new ArgumentOutOfRangeException(nameof(request), outcome, "Unknown e-mail change confirmation outcome."),
        };
    }
}