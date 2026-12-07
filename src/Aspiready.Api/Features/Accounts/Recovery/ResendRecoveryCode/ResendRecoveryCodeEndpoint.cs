using System.Globalization;

using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.RateLimiting;
using Aspiready.Core.Features.Accounts.Recovery.CheckRecoveryResend;
using Aspiready.Core.Features.Accounts.Recovery.ResendRecoveryCode;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Recovery.ResendRecoveryCode;

internal static class ResendRecoveryCodeEndpoint
{
    public static RouteGroupBuilder MapResendRecoveryCode(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/code", Handle)
            .WithName("ResendRecoveryCode")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Requests a new recovery code.
    /// </summary>
    /// <remarks>
    /// Accepted only 60 seconds or more after the previous code request, for every address alike; earlier requests answer 429 with the seconds to wait in <c>Retry-After</c>.
    /// The new code replaces the previous one once it is sent, the failed attempts are kept and the recovery cookie is issued again with a new expiry.
    /// Like the first request, the answer never reveals whether a code was sent, and at most three codes per address and hour are sent.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="recoveryCookie">The recovery cookie.</param>
    /// <param name="limiter">The request limiter.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="202">The request was accepted and the recovery cookie is issued again.</response>
    /// <response code="400">There is no recovery in the proof stage (code <c>recovery.invalid</c>) or the antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="429">A code was requested less than 60 seconds ago (code <c>recovery.resendTooSoon</c>) or there are too many requests (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Accepted<RecoveryCodeRequestResponse>, ProblemHttpResult>> Handle(
        IMessageBus bus,
        RecoveryCookie recoveryCookie,
        ValkeyRateLimiter limiter,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(recoveryCookie);
        ArgumentNullException.ThrowIfNull(limiter);
        ArgumentNullException.ThrowIfNull(httpContext);

        RecoveryCookieState? state = recoveryCookie.Read(httpContext.Request);

        if (state is null)
        {
            return RecoveryCookie.Refuse(httpContext.Response);
        }

        CheckRecoveryResendResult check = await bus
            .InvokeAsync<CheckRecoveryResendResult>(new CheckRecoveryResendQuery(state.RecoveryId, state.StateVersion), cancellationToken)
            .ConfigureAwait(false);

        if (check.Outcome != CheckRecoveryResendOutcome.Allowed)
        {
            return check.Outcome == CheckRecoveryResendOutcome.TooSoon
                ? RefuseTooSoon(httpContext, check.RetryAfterSeconds)
                : RecoveryCookie.Refuse(httpContext.Response);
        }

        RecoveryDeliveryDecision delivery = await RecoveryDeliveryLimit.DecideAsync(limiter, check.EmailHash, cancellationToken).ConfigureAwait(false);

        if (delivery == RecoveryDeliveryDecision.Unavailable)
        {
            return ApiProblems.RateLimitUnavailable();
        }

        ResendRecoveryCodeCommand command = new(state.RecoveryId, state.StateVersion, delivery == RecoveryDeliveryDecision.Allowed);
        ResendRecoveryCodeResult result = await bus.InvokeAsync<ResendRecoveryCodeResult>(command, cancellationToken).ConfigureAwait(false);

        return ToResponse(result, recoveryCookie, state, httpContext);
    }

    private static Results<Accepted<RecoveryCodeRequestResponse>, ProblemHttpResult> ToResponse(ResendRecoveryCodeResult result, RecoveryCookie recoveryCookie, RecoveryCookieState state, HttpContext httpContext)
    {
        return result.Outcome switch
        {
            ResendRecoveryCodeOutcome.Resent => Accept(recoveryCookie, state, result, httpContext),
            ResendRecoveryCodeOutcome.TooSoon => RefuseTooSoon(httpContext, result.RetryAfterSeconds),
            ResendRecoveryCodeOutcome.Invalid => RecoveryCookie.Refuse(httpContext.Response),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Unknown resend outcome."),
        };
    }

    private static Accepted<RecoveryCodeRequestResponse> Accept(RecoveryCookie recoveryCookie, RecoveryCookieState state, ResendRecoveryCodeResult result, HttpContext httpContext)
    {
        recoveryCookie.Write(httpContext.Response, state.RecoveryId, state.StateVersion, result.ExpiresAt);

        return TypedResults.Accepted(uri: (string?)null, new RecoveryCodeRequestResponse(result.ResendAvailableAt, result.ExpiresAt));
    }

    private static ProblemHttpResult RefuseTooSoon(HttpContext httpContext, int seconds)
    {
        httpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);

        return ApiProblems.RecoveryResendTooSoon();
    }
}