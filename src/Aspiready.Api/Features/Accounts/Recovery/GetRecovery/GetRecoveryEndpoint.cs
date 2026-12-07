using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Core.Features.Accounts.Recovery.GetRecovery;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Recovery.GetRecovery;

internal static class GetRecoveryEndpoint
{
    private const string ProofStage = "proof";

    private const string SessionStage = "session";

    public static RouteGroupBuilder MapGetRecovery(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet(string.Empty, Handle)
            .WithName("GetRecovery")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Reads the state of the recovery the browser carries.
    /// </summary>
    /// <remarks>
    /// The client calls it when a recovery page opens or reloads, for example after a language switch, to restore the stage, the expiry and the remaining attempts.
    /// It reads the recovery cookie and changes nothing.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="recoveryCookie">The recovery cookie.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The recovery is valid.</response>
    /// <response code="400">There is no valid recovery: missing, expired, cancelled or discarded (code <c>recovery.invalid</c>).</response>
    /// <response code="429">Too many requests (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Ok<RecoveryStateResponse>, ProblemHttpResult>> Handle(IMessageBus bus, RecoveryCookie recoveryCookie, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(recoveryCookie);
        ArgumentNullException.ThrowIfNull(httpContext);

        RecoveryCookieState? state = recoveryCookie.Read(httpContext.Request);

        if (state is null)
        {
            return RecoveryCookie.Refuse(httpContext.Response);
        }

        GetRecoveryResult result = await bus
            .InvokeAsync<GetRecoveryResult>(new GetRecoveryQuery(state.RecoveryId, state.StateVersion), cancellationToken)
            .ConfigureAwait(false);

        return result.Outcome != GetRecoveryOutcome.Found
            ? (Results<Ok<RecoveryStateResponse>, ProblemHttpResult>)RecoveryCookie.Refuse(httpContext.Response)
            : (Results<Ok<RecoveryStateResponse>, ProblemHttpResult>)TypedResults.Ok(new RecoveryStateResponse(
            result.Stage == RecoveryStage.ProofPending ? ProofStage : SessionStage,
            result.ExpiresAt,
            result.ResendAvailableAt,
            result.AttemptsRemaining,
            result.PasskeyRegistered,
            result.TotpRequired,
            result.TotpConfirmed));
    }
}