using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Accounts.Recovery.ConfirmRecoveryTotp;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Recovery.ConfirmRecoveryTotp;

internal static class ConfirmRecoveryTotpEndpoint
{
    public static RouteGroupBuilder MapConfirmRecoveryTotp(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/totp/confirmation", Handle)
            .WithName("ConfirmRecoveryTotp")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Confirms the new authenticator key with a code from the authenticator app.
    /// </summary>
    /// <remarks>
    /// A correct code that was not used before marks the key as confirmed. The account keeps its current key until the recovery is completed.
    /// Each wrong or already used code spends one of five attempts; the fifth failure discards the pending key and a new one must be started.
    /// A code that is not six digits is rejected with <c>totp.code.format</c> and does not spend an attempt.
    /// </remarks>
    /// <param name="request">The code.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="recoveryCookie">The recovery cookie.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The key is confirmed.</response>
    /// <response code="400">The code is wrong or already used (code <c>totp.codeInvalid</c> with <c>attemptsRemaining</c>), it is not six digits (code <c>totp.code.format</c>), there is no open recovery session or no pending key (code <c>recovery.invalid</c>) or the antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="409">The account does not have TOTP (code <c>recovery.totpNotRequired</c>).</response>
    /// <response code="429">Too many attempts from this address (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(ConfirmRecoveryTotpRequest request, IMessageBus bus, RecoveryCookie recoveryCookie, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(recoveryCookie);
        ArgumentNullException.ThrowIfNull(httpContext);

        RecoveryCookieState? state = recoveryCookie.Read(httpContext.Request);

        if (state is null)
        {
            return RecoveryCookie.Refuse(httpContext.Response);
        }

        ConfirmRecoveryTotpCommand command = new(state.RecoveryId, state.StateVersion, request.Code);
        ConfirmRecoveryTotpResult result = await bus.InvokeAsync<ConfirmRecoveryTotpResult>(command, cancellationToken).ConfigureAwait(false);

        return ToResponse(result, httpContext);
    }

    private static Results<NoContent, ProblemHttpResult> ToResponse(ConfirmRecoveryTotpResult result, HttpContext httpContext)
    {
        return result.Outcome switch
        {
            ConfirmRecoveryTotpOutcome.Confirmed => TypedResults.NoContent(),
            ConfirmRecoveryTotpOutcome.CodeInvalid => ApiProblems.TotpCodeInvalid(result.AttemptsRemaining),
            ConfirmRecoveryTotpOutcome.CodeMalformed => ApiProblems.TotpCodeFormat(),
            ConfirmRecoveryTotpOutcome.NotRequired => ApiProblems.RecoveryTotpNotRequired(),
            ConfirmRecoveryTotpOutcome.Invalid => RecoveryCookie.Refuse(httpContext.Response),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Unknown recovery TOTP confirmation outcome."),
        };
    }
}