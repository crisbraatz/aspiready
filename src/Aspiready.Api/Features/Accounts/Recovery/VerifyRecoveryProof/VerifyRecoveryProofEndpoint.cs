using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Accounts.Recovery.VerifyRecoveryProof;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Recovery.VerifyRecoveryProof;

internal static class VerifyRecoveryProofEndpoint
{
    public static RouteGroupBuilder MapVerifyRecoveryProof(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/proof", Handle)
            .WithName("VerifyRecoveryProof")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Proves ownership of the account with the e-mail code and the recovery key, and opens the recovery session.
    /// </summary>
    /// <remarks>
    /// Both proofs are always required together; neither opens a session alone. Every wrong, expired, replaced or unusable proof, including those for unknown or blocked accounts, answers the same <c>recovery.proofInvalid</c> problem with the attempts that remain.
    /// At most five attempts are allowed per recovery; the fifth failure deletes the recovery and its cookie and answers <c>recovery.attemptsExhausted</c>.
    /// Values that are not six digits or not a recovery key are rejected with field errors and do not count as an attempt.
    /// Success moves the recovery to the session stage for 15 minutes, issues the recovery cookie again with a new state version and issues a fresh antiforgery token.
    /// </remarks>
    /// <param name="request">The code and the recovery key.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="recoveryCookie">The recovery cookie.</param>
    /// <param name="antiforgery">Issues the antiforgery token after the session opens.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The proof was accepted and the recovery session is open.</response>
    /// <response code="400">The proof is wrong (code <c>recovery.proofInvalid</c> with <c>attemptsRemaining</c>), the attempts are exhausted (code <c>recovery.attemptsExhausted</c>), there is no valid recovery (code <c>recovery.invalid</c>), a value has the wrong format (codes <c>recovery.code.format</c> and <c>recovery.key.format</c>) or the antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="429">Too many attempts (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Ok<RecoverySessionResponse>, ProblemHttpResult>> Handle(
        VerifyRecoveryProofRequest request,
        IMessageBus bus,
        RecoveryCookie recoveryCookie,
        IAntiforgery antiforgery,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(recoveryCookie);
        ArgumentNullException.ThrowIfNull(antiforgery);
        ArgumentNullException.ThrowIfNull(httpContext);

        RecoveryCookieState? state = recoveryCookie.Read(httpContext.Request);

        if (state is null)
        {
            return RecoveryCookie.Refuse(httpContext.Response);
        }

        VerifyRecoveryProofCommand command = new(state.RecoveryId, state.StateVersion, request.Code, request.RecoveryKey, httpContext.Connection.RemoteIpAddress?.ToString());
        VerifyRecoveryProofResult result = await bus.InvokeAsync<VerifyRecoveryProofResult>(command, cancellationToken).ConfigureAwait(false);

        return ToResponse(result, recoveryCookie, antiforgery, httpContext);
    }

    private static Results<Ok<RecoverySessionResponse>, ProblemHttpResult> ToResponse(VerifyRecoveryProofResult result, RecoveryCookie recoveryCookie, IAntiforgery antiforgery, HttpContext httpContext)
    {
        return result.Outcome switch
        {
            VerifyRecoveryProofOutcome.SessionOpened => OpenSession(result, recoveryCookie, antiforgery, httpContext),
            VerifyRecoveryProofOutcome.ProofInvalid => ApiProblems.RecoveryProofInvalid(result.AttemptsRemaining),
            VerifyRecoveryProofOutcome.AttemptsExhausted => RefuseExhausted(httpContext),
            VerifyRecoveryProofOutcome.Invalid => RecoveryCookie.Refuse(httpContext.Response),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Unknown recovery proof outcome."),
        };
    }

    private static Ok<RecoverySessionResponse> OpenSession(VerifyRecoveryProofResult result, RecoveryCookie recoveryCookie, IAntiforgery antiforgery, HttpContext httpContext)
    {
        recoveryCookie.Write(httpContext.Response, result.RecoveryId, result.StateVersion, result.ExpiresAt);
        AntiforgeryTokens.Issue(antiforgery, httpContext);

        return TypedResults.Ok(new RecoverySessionResponse(result.TotpRequired, result.ExpiresAt));
    }

    private static ProblemHttpResult RefuseExhausted(HttpContext httpContext)
    {
        RecoveryCookie.Delete(httpContext.Response);

        return ApiProblems.RecoveryAttemptsExhausted();
    }
}