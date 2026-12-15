using System.Globalization;

using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.RateLimiting;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts.Email.CheckEmailChangeGrant;
using Aspiready.Core.Features.Accounts.Email.RequestEmailChange;
using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Email.RequestEmailChange;

internal static class RequestEmailChangeEndpoint
{
    private const int NoticePendingRetrySeconds = 5;

    public static RouteGroupBuilder MapRequestEmailChange(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/email-change", Handle)
            .WithName("RequestEmailChange")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Asks to change the e-mail address of the signed-in account.
    /// </summary>
    /// <remarks>
    /// Needs a ready grant for <c>email.change</c>, which is consumed once the address passed the format and same-address checks. A free address and an address that already has an account get the same answer and the same work: only the e-mail that reaches the new address differs, a 6-digit code for a free one and a notice without code for a taken one.
    /// The request replaces any earlier unfinished request of the account and expires after 15 minutes. At most three messages per address and hour are sent, counted only for requests with a usable grant; the answer never reveals whether one was sent. Nothing changes on the account until the code is confirmed.
    /// </remarks>
    /// <param name="request">The grant and the new address.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="normalizer">Normalizes the address like the account store does.</param>
    /// <param name="emailHasher">Hashes the normalized address for the per-address limit.</param>
    /// <param name="limiter">The request limiter.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="202">The request was accepted.</response>
    /// <response code="400">The address is not valid (code <c>emailChange.email.format</c>), is the current address (code <c>emailChange.sameAddress</c>) or the antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The grant is missing (code <c>grant.required</c>) or is unknown, expired, not ready, used, of another account or for another action (code <c>grant.invalid</c>).</response>
    /// <response code="429">Too many requests (code <c>rateLimit.exceeded</c>), or the notice of the previous change is still being sent. The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Accepted<EmailChangeRequestResponse>, ProblemHttpResult>> Handle(
        RequestEmailChangeRequest request,
        IMessageBus bus,
        ILookupNormalizer normalizer,
        EmailAddressHasher emailHasher,
        ValkeyRateLimiter limiter,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(normalizer);
        ArgumentNullException.ThrowIfNull(emailHasher);
        ArgumentNullException.ThrowIfNull(limiter);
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

        string? email = request.Email?.Trim();
        string emailHash = string.Empty;
        bool deliveryAllowed = false;

        bool grantUsable = await bus.InvokeAsync<bool>(new CheckEmailChangeGrantQuery(session.AccountId, grantId), cancellationToken).ConfigureAwait(false);

        if (grantUsable && RequestEmailChangeValidator.IsValidAddress(email))
        {
            emailHash = await emailHasher.HashAsync(normalizer.NormalizeEmail(email), cancellationToken).ConfigureAwait(false);
            EmailChangeDeliveryDecision decision = await EmailChangeDeliveryLimit.DecideAsync(limiter, emailHash, cancellationToken).ConfigureAwait(false);

            if (decision == EmailChangeDeliveryDecision.Unavailable)
            {
                return ApiProblems.RateLimitUnavailable();
            }

            deliveryAllowed = decision == EmailChangeDeliveryDecision.Allowed;
        }

        RequestEmailChangeCommand command = new(session.AccountId, grantId, email, emailHash, deliveryAllowed, httpContext.Connection.RemoteIpAddress?.ToString());
        RequestEmailChangeResult result = await bus.InvokeAsync<RequestEmailChangeResult>(command, cancellationToken).ConfigureAwait(false);

        return result.Outcome switch
        {
            RequestEmailChangeOutcome.Requested => TypedResults.Accepted(uri: (string?)null, new EmailChangeRequestResponse(result.ResendAvailableAt, result.ExpiresAt)),
            RequestEmailChangeOutcome.SameAddress => ApiProblems.EmailChangeSameAddress(),
            RequestEmailChangeOutcome.NoticePending => RefuseNoticePending(httpContext),
            RequestEmailChangeOutcome.GrantInvalid => ApiProblems.GrantInvalid(),
            _ => throw new ArgumentOutOfRangeException(nameof(request), result.Outcome, "Unknown e-mail change request outcome."),
        };
    }

    private static ProblemHttpResult RefuseNoticePending(HttpContext httpContext)
    {
        httpContext.Response.Headers.RetryAfter = NoticePendingRetrySeconds.ToString(CultureInfo.InvariantCulture);

        return ApiProblems.RateLimitExceeded();
    }
}