using System.Globalization;

using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.RateLimiting;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts.Email.CheckEmailChangeResend;
using Aspiready.Core.Features.Accounts.Email.ResendEmailChangeCode;
using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Email.ResendEmailChangeCode;

internal static class ResendEmailChangeCodeEndpoint
{
    public static RouteGroupBuilder MapResendEmailChangeCode(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/email-change/resend", Handle)
            .WithName("ResendEmailChangeCode")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Requests a new code for the pending e-mail change.
    /// </summary>
    /// <remarks>
    /// Accepted only 60 seconds or more after the previous code request; earlier requests answer 429 with the seconds to wait in <c>Retry-After</c>.
    /// The new code replaces the previous one once it is sent, the failed attempts are kept and the request expires 15 minutes after this one. Like the first request, the answer never reveals whether a message was sent, and at most three messages per address and hour are sent.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="emailHasher">Hashes the new address for the per-address limit.</param>
    /// <param name="limiter">The request limiter.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="202">The request was accepted.</response>
    /// <response code="400">There is no e-mail change waiting for a code (code <c>emailChange.notPending</c>) or the antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="429">A code was requested less than 60 seconds ago or there are too many requests (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Accepted<EmailChangeRequestResponse>, ProblemHttpResult>> Handle(
        IMessageBus bus,
        EmailAddressHasher emailHasher,
        ValkeyRateLimiter limiter,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(emailHasher);
        ArgumentNullException.ThrowIfNull(limiter);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        CheckEmailChangeResendResult check = await bus
            .InvokeAsync<CheckEmailChangeResendResult>(new CheckEmailChangeResendQuery(session.AccountId), cancellationToken)
            .ConfigureAwait(false);

        if (check.Outcome != CheckEmailChangeResendOutcome.Allowed)
        {
            return check.Outcome == CheckEmailChangeResendOutcome.TooSoon
                ? RefuseTooSoon(httpContext, check.RetryAfterSeconds)
                : ApiProblems.EmailChangeNotPending();
        }

        string emailHash = await emailHasher.HashAsync(check.NormalizedNewEmail, cancellationToken).ConfigureAwait(false);
        EmailChangeDeliveryDecision delivery = await EmailChangeDeliveryLimit.DecideAsync(limiter, emailHash, cancellationToken).ConfigureAwait(false);

        if (delivery == EmailChangeDeliveryDecision.Unavailable)
        {
            return ApiProblems.RateLimitUnavailable();
        }

        ResendEmailChangeCodeCommand command = new(session.AccountId, delivery == EmailChangeDeliveryDecision.Allowed);
        ResendEmailChangeCodeResult result = await bus.InvokeAsync<ResendEmailChangeCodeResult>(command, cancellationToken).ConfigureAwait(false);

        return ToResponse(result, httpContext);
    }

    private static Results<Accepted<EmailChangeRequestResponse>, ProblemHttpResult> ToResponse(ResendEmailChangeCodeResult result, HttpContext httpContext)
    {
        return result.Outcome switch
        {
            ResendEmailChangeCodeOutcome.Resent => TypedResults.Accepted(uri: (string?)null, new EmailChangeRequestResponse(result.ResendAvailableAt, result.ExpiresAt)),
            ResendEmailChangeCodeOutcome.TooSoon => RefuseTooSoon(httpContext, result.RetryAfterSeconds),
            ResendEmailChangeCodeOutcome.NotPending => ApiProblems.EmailChangeNotPending(),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Unknown resend outcome."),
        };
    }

    private static ProblemHttpResult RefuseTooSoon(HttpContext httpContext, int seconds)
    {
        httpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);

        return ApiProblems.RateLimitExceeded();
    }
}