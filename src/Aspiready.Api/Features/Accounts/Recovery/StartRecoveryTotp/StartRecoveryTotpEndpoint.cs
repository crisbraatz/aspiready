using Aspiready.Api.Features.Accounts.Totp.StartTotpEnrollment;
using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Accounts.Recovery.StartRecoveryTotp;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Recovery.StartRecoveryTotp;

internal static class StartRecoveryTotpEndpoint
{
    public static RouteGroupBuilder MapStartRecoveryTotp(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/totp", Handle)
            .WithName("StartRecoveryTotp")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Creates the new authenticator key of the account being recovered.
    /// </summary>
    /// <remarks>
    /// Requires an open recovery session of an account that has TOTP. The key is kept with the recovery, never on the account, until the recovery is completed.
    /// Calling it again replaces the pending key, clears an earlier confirmation and resets the attempts. The key appears only in this response, which is never cached.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="recoveryCookie">The recovery cookie.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The pending key.</response>
    /// <response code="400">There is no open recovery session (code <c>recovery.invalid</c>) or the antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="409">The account does not have TOTP (code <c>recovery.totpNotRequired</c>).</response>
    /// <response code="429">Too many requests (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Ok<TotpEnrollmentResponse>, ProblemHttpResult>> Handle(IMessageBus bus, RecoveryCookie recoveryCookie, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(recoveryCookie);
        ArgumentNullException.ThrowIfNull(httpContext);

        RecoveryCookieState? state = recoveryCookie.Read(httpContext.Request);

        if (state is null)
        {
            return RecoveryCookie.Refuse(httpContext.Response);
        }

        StartRecoveryTotpResult result = await bus.InvokeAsync<StartRecoveryTotpResult>(new StartRecoveryTotpCommand(state.RecoveryId, state.StateVersion), cancellationToken).ConfigureAwait(false);

        return ToResponse(result, httpContext);
    }

    private static Results<Ok<TotpEnrollmentResponse>, ProblemHttpResult> ToResponse(StartRecoveryTotpResult result, HttpContext httpContext)
    {
        return result.Outcome switch
        {
            StartRecoveryTotpOutcome.Started => TypedResults.Ok(new TotpEnrollmentResponse(result.QrCode!, result.ManualKey!, result.Issuer!, result.AccountLabel!)),
            StartRecoveryTotpOutcome.NotRequired => ApiProblems.RecoveryTotpNotRequired(),
            StartRecoveryTotpOutcome.Invalid => RecoveryCookie.Refuse(httpContext.Response),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Unknown recovery TOTP outcome."),
        };
    }
}