using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.RateLimiting;
using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Core.Features.Accounts.Recovery.StartRecovery;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Recovery.StartRecovery;

internal static class StartRecoveryEndpoint
{
    public static RouteGroupBuilder MapStartRecovery(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost(string.Empty, Handle)
            .WithName("StartRecovery")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Starts the recovery of an account from its e-mail address.
    /// </summary>
    /// <remarks>
    /// Every valid address gets the same answer, the same headers and a recovery cookie with the same attributes, whether or not it belongs to an account that can be recovered.
    /// Only an active account with a confirmed address receives a code by e-mail, and at most three codes per address and hour are sent; the response never reveals whether a code was sent.
    /// A recovery cookie from an earlier request is replaced.
    /// </remarks>
    /// <param name="request">The e-mail address.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="recoveryCookie">The recovery cookie.</param>
    /// <param name="normalizer">Normalizes the address like the account store does.</param>
    /// <param name="emailHasher">Hashes the normalized address for the per-address limit.</param>
    /// <param name="limiter">The request limiter.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="202">The request was accepted and the recovery cookie is set.</response>
    /// <response code="400">The address is not valid (code <c>recovery.email.format</c>) or the antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="429">Too many requests (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Accepted<RecoveryCodeRequestResponse>, ProblemHttpResult>> Handle(
        StartRecoveryRequest request,
        IMessageBus bus,
        RecoveryCookie recoveryCookie,
        ILookupNormalizer normalizer,
        EmailAddressHasher emailHasher,
        ValkeyRateLimiter limiter,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(recoveryCookie);
        ArgumentNullException.ThrowIfNull(normalizer);
        ArgumentNullException.ThrowIfNull(emailHasher);
        ArgumentNullException.ThrowIfNull(limiter);
        ArgumentNullException.ThrowIfNull(httpContext);

        string? email = request.Email?.Trim();
        string emailHash = string.Empty;
        bool deliveryAllowed = false;

        if (email is { Length: > 0 and <= StartRecoveryValidator.EmailMaxLength })
        {
            emailHash = await emailHasher.HashAsync(normalizer.NormalizeEmail(email), cancellationToken).ConfigureAwait(false);
            RecoveryDeliveryDecision decision = await RecoveryDeliveryLimit.DecideAsync(limiter, emailHash, cancellationToken).ConfigureAwait(false);

            if (decision == RecoveryDeliveryDecision.Unavailable)
            {
                return ApiProblems.RateLimitUnavailable();
            }

            deliveryAllowed = decision == RecoveryDeliveryDecision.Allowed;
        }

        StartRecoveryCommand command = new(email, emailHash, deliveryAllowed, recoveryCookie.Read(httpContext.Request)?.RecoveryId);
        StartRecoveryResult result = await bus.InvokeAsync<StartRecoveryResult>(command, cancellationToken).ConfigureAwait(false);

        recoveryCookie.Write(httpContext.Response, result.RecoveryId, result.StateVersion, result.ExpiresAt);

        return TypedResults.Accepted(uri: (string?)null, new RecoveryCodeRequestResponse(result.ResendAvailableAt, result.ExpiresAt));
    }
}