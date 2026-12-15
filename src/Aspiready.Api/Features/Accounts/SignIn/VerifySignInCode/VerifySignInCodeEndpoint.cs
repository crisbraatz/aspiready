using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Accounts.SignIn.VerifySignInCode;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

using Wolverine;

using SessionOptions = Aspiready.Core.Features.Accounts.Sessions.SessionOptions;

namespace Aspiready.Api.Features.Accounts.SignIn.VerifySignInCode;

internal static class VerifySignInCodeEndpoint
{
    public static RouteGroupBuilder MapVerifySignInCode(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/challenge/code", Handle)
            .WithName("VerifySignInCode")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Completes a sign-in with the TOTP code.
    /// </summary>
    /// <remarks>
    /// Needs the partial sign-in cookie set by the passkey step. A correct code that was not used before creates the session, deletes the partial sign-in, ends the session the request carried and issues a fresh antiforgery token.
    /// A wrong or already used code counts as an attempt; the fifth wrong code discards the partial sign-in, and the response then reports zero attempts remaining.
    /// A code that is not six digits is rejected with <c>totp.code.format</c> and is not counted.
    /// </remarks>
    /// <param name="request">The code.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="challengeCookie">The partial sign-in cookie.</param>
    /// <param name="antiforgery">Issues the antiforgery token for the new identity.</param>
    /// <param name="sessionOptions">The session lifetimes.</param>
    /// <param name="localization">The localization settings of the installation.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The session was created and the cookie is set. The body holds the language and appearance of the account.</response>
    /// <response code="400">The code is wrong or already used (code <c>totp.codeInvalid</c> with <c>attemptsRemaining</c>), it is not six digits (code <c>totp.code.format</c>), there is no valid partial sign-in (code <c>signIn.challengeInvalid</c>) or the antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="429">Too many attempts for this account or address (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Ok<VerifySignInCodeResponse>, ProblemHttpResult>> Handle(
        VerifySignInCodeRequest request,
        IMessageBus bus,
        SignInChallengeCookie challengeCookie,
        IAntiforgery antiforgery,
        IOptions<SessionOptions> sessionOptions,
        IOptions<LocalizationOptions> localization,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(challengeCookie);
        ArgumentNullException.ThrowIfNull(antiforgery);
        ArgumentNullException.ThrowIfNull(sessionOptions);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(httpContext);

        SignInChallengeState? state = challengeCookie.Read(httpContext.Request);

        if (state is null)
        {
            return ApiProblems.SignInChallengeInvalid();
        }

        VerifySignInCodeCommand command = new(
            state.ChallengeId,
            state.AccountId,
            request.Code,
            httpContext.Connection.RemoteIpAddress?.ToString(),
            httpContext.Request.Headers.UserAgent.ToString(),
            SessionCookie.ReadHash(httpContext.Request));

        VerifySignInCodeResult result = await bus.InvokeAsync<VerifySignInCodeResult>(command, cancellationToken).ConfigureAwait(false);

        return ToResponse(result, sessionOptions.Value, localization.Value, antiforgery, httpContext);
    }

    private static Results<Ok<VerifySignInCodeResponse>, ProblemHttpResult> ToResponse(VerifySignInCodeResult result, SessionOptions sessionOptions, LocalizationOptions localization, IAntiforgery antiforgery, HttpContext httpContext)
    {
        return result.Outcome switch
        {
            VerifySignInCodeOutcome.SignedIn => CompleteSignIn(result, sessionOptions, localization, antiforgery, httpContext),
            VerifySignInCodeOutcome.CodeMalformed => ApiProblems.TotpCodeFormat(),
            VerifySignInCodeOutcome.CodeInvalid => RefuseCode(result.AttemptsRemaining, httpContext),
            VerifySignInCodeOutcome.ChallengeInvalid => RefuseChallenge(httpContext),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Unknown sign-in code outcome."),
        };
    }

    private static Ok<VerifySignInCodeResponse> CompleteSignIn(VerifySignInCodeResult result, SessionOptions sessionOptions, LocalizationOptions localization, IAntiforgery antiforgery, HttpContext httpContext)
    {
        SignInChallengeCookie.Delete(httpContext.Response);
        SessionSignIn.Complete(httpContext, antiforgery, sessionOptions, result.SessionToken!, result.SessionId!.Value, result.AccountId!.Value);

        return TypedResults.Ok(new VerifySignInCodeResponse(RequestLanguage.Resolve(localization, result.Language), result.Appearance!.Value.ToString()));
    }

    private static ProblemHttpResult RefuseCode(int attemptsRemaining, HttpContext httpContext)
    {
        if (attemptsRemaining == 0)
        {
            SignInChallengeCookie.Delete(httpContext.Response);
        }

        return ApiProblems.TotpCodeInvalid(attemptsRemaining);
    }

    private static ProblemHttpResult RefuseChallenge(HttpContext httpContext)
    {
        SignInChallengeCookie.Delete(httpContext.Response);

        return ApiProblems.SignInChallengeInvalid();
    }
}