using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Accounts.SignIn.GetSignInChallenge;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.SignIn.GetSignInChallenge;

internal static class GetSignInChallengeEndpoint
{
    public static RouteGroupBuilder MapGetSignInChallenge(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("/challenge", Handle)
            .WithName("GetSignInChallenge")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Reads the partial sign-in that waits for a TOTP code.
    /// </summary>
    /// <remarks>
    /// The client calls it when the code page opens or reloads, for example after a language switch, to restore the remaining attempts and the expiry.
    /// It reads the partial sign-in cookie and changes nothing.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="challengeCookie">The partial sign-in cookie.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The partial sign-in is valid.</response>
    /// <response code="400">There is no valid partial sign-in: missing, expired or discarded (code <c>signIn.challengeInvalid</c>).</response>
    /// <response code="429">Too many attempts (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Ok<SignInChallengeResponse>, ProblemHttpResult>> Handle(IMessageBus bus, SignInChallengeCookie challengeCookie, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(challengeCookie);
        ArgumentNullException.ThrowIfNull(httpContext);

        SignInChallengeState? state = challengeCookie.Read(httpContext.Request);

        if (state is null)
        {
            return ApiProblems.SignInChallengeInvalid();
        }

        GetSignInChallengeResult result = await bus
            .InvokeAsync<GetSignInChallengeResult>(new GetSignInChallengeQuery(state.ChallengeId, state.AccountId), cancellationToken)
            .ConfigureAwait(false);

        if (result.Outcome != GetSignInChallengeOutcome.Found)
        {
            SignInChallengeCookie.Delete(httpContext.Response);

            return ApiProblems.SignInChallengeInvalid();
        }

        return TypedResults.Ok(new SignInChallengeResponse(result.AttemptsRemaining, result.ExpiresAt!.Value));
    }
}