using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Accounts.Totp.ConfirmTotpEnrollment;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Totp.ConfirmTotpEnrollment;

internal static class ConfirmTotpEnrollmentEndpoint
{
    public static RouteGroupBuilder MapConfirmTotpEnrollment(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/enrollment/confirmation", Handle)
            .WithName("ConfirmTotpEnrollment")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Turns TOTP on with a code from the authenticator app.
    /// </summary>
    /// <remarks>
    /// A correct code that was not used before consumes the grant, enables TOTP, writes the audit entry and queues the notification e-mail.
    /// A wrong or already used code keeps the pending key and the grant. A code that is not six digits is rejected with <c>totp.code.format</c>.
    /// When the grant has expired the pending key is discarded.
    /// </remarks>
    /// <param name="request">The grant and the code.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">TOTP is enabled.</response>
    /// <response code="400">The code is wrong or already used (code <c>totp.codeInvalid</c>), it is not six digits (code <c>totp.code.format</c>) or the antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The grant is missing (code <c>grant.required</c>) or is unknown, expired, not ready, of another account or for another action (code <c>grant.invalid</c>).</response>
    /// <response code="409">TOTP is already enabled (code <c>totp.alreadyEnabled</c>).</response>
    /// <response code="429">Too many attempts for this account or address (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(ConfirmTotpEnrollmentRequest request, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bus);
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

        ConfirmTotpEnrollmentCommand command = new(session.AccountId, grantId, request.Code, httpContext.Connection.RemoteIpAddress?.ToString());
        ConfirmTotpEnrollmentResult result = await bus.InvokeAsync<ConfirmTotpEnrollmentResult>(command, cancellationToken).ConfigureAwait(false);

        return ToResponse(result);
    }

    private static Results<NoContent, ProblemHttpResult> ToResponse(ConfirmTotpEnrollmentResult result)
    {
        return result.Outcome switch
        {
            ConfirmTotpEnrollmentOutcome.Enabled => TypedResults.NoContent(),
            ConfirmTotpEnrollmentOutcome.AlreadyEnabled => ApiProblems.TotpAlreadyEnabled(),
            ConfirmTotpEnrollmentOutcome.CodeMalformed => ApiProblems.TotpCodeFormat(),
            ConfirmTotpEnrollmentOutcome.CodeInvalid => ApiProblems.TotpCodeInvalid(),
            ConfirmTotpEnrollmentOutcome.GrantInvalid => ApiProblems.GrantInvalid(),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Unknown enrollment confirmation outcome."),
        };
    }
}