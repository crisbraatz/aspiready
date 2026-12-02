using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Accounts.Totp.StartTotpEnrollment;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Totp.StartTotpEnrollment;

internal static class StartTotpEnrollmentEndpoint
{
    public static RouteGroupBuilder MapStartTotpEnrollment(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/enrollment", Handle)
            .WithName("StartTotpEnrollment")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Creates a pending authenticator key and returns it for the enrollment dialog.
    /// </summary>
    /// <remarks>
    /// Needs a ready grant for <c>totp.enable</c>; the grant is not consumed here. Calling it again replaces the pending key.
    /// The key appears only in this response, which is never cached. TOTP stays off until the confirmation endpoint accepts a code.
    /// </remarks>
    /// <param name="request">The grant.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The pending key.</response>
    /// <response code="400">The antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The grant is missing (code <c>grant.required</c>) or is unknown, expired, not ready, of another account or for another action (code <c>grant.invalid</c>).</response>
    /// <response code="409">TOTP is already enabled (code <c>totp.alreadyEnabled</c>).</response>
    /// <response code="429">Too many requests for this account or address (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Ok<TotpEnrollmentResponse>, ProblemHttpResult>> Handle(StartTotpEnrollmentRequest request, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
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

        StartTotpEnrollmentResult result = await bus
            .InvokeAsync<StartTotpEnrollmentResult>(new StartTotpEnrollmentCommand(session.AccountId, grantId), cancellationToken)
            .ConfigureAwait(false);

        return ToResponse(result);
    }

    private static Results<Ok<TotpEnrollmentResponse>, ProblemHttpResult> ToResponse(StartTotpEnrollmentResult result)
    {
        return result.Outcome switch
        {
            StartTotpEnrollmentOutcome.Started => TypedResults.Ok(new TotpEnrollmentResponse(result.QrCode!, result.ManualKey!, result.Issuer!, result.AccountLabel!)),
            StartTotpEnrollmentOutcome.AlreadyEnabled => ApiProblems.TotpAlreadyEnabled(),
            StartTotpEnrollmentOutcome.GrantInvalid => ApiProblems.GrantInvalid(),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Unknown enrollment outcome."),
        };
    }
}