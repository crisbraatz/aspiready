using Aspiready.Core.Features.Accounts.SignIn.CancelSignInChallenge;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.SignIn.CancelSignInChallenge;

internal static class CancelSignInChallengeEndpoint
{
    public static RouteGroupBuilder MapCancelSignInChallenge(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapDelete("/challenge", Handle)
            .WithName("CancelSignInChallenge")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Cancels the partial sign-in so the person can start again with the passkey.
    /// </summary>
    /// <remarks>
    /// Deletes the server-side state and the partial sign-in cookie. It succeeds even when there is nothing to cancel.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="challengeCookie">The partial sign-in cookie.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The partial sign-in no longer exists.</response>
    /// <response code="400">The antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="429">Too many attempts (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<NoContent> Handle(IMessageBus bus, SignInChallengeCookie challengeCookie, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(challengeCookie);
        ArgumentNullException.ThrowIfNull(httpContext);

        SignInChallengeState? state = challengeCookie.Read(httpContext.Request);

        if (state is not null)
        {
            await bus.InvokeAsync(new CancelSignInChallengeCommand(state.ChallengeId, state.AccountId), cancellationToken).ConfigureAwait(false);
        }

        SignInChallengeCookie.Delete(httpContext.Response);

        return TypedResults.NoContent();
    }
}