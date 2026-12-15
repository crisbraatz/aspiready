using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.SignIn.SignInWithPasskey;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

using Wolverine;

using SessionOptions = Aspiready.Core.Features.Accounts.Sessions.SessionOptions;

namespace Aspiready.Api.Features.Accounts.SignIn.SignInWithPasskey;

internal static class SignInWithPasskeyEndpoint
{
    public static RouteGroupBuilder MapSignInWithPasskey(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost(string.Empty, Handle)
            .WithName("SignInWithPasskey")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Signs in with a discoverable passkey.
    /// </summary>
    /// <remarks>
    /// Verifies the assertion (user verification required) against the options of the same browser and consumes their server-side challenge, so an assertion can be used once.
    /// Without TOTP the response sets the session cookie, ends the session the request carried and issues a fresh antiforgery token.
    /// With TOTP enabled no session is created: the response sets the partial sign-in cookie, valid for five minutes, and the client continues at the challenge endpoints.
    /// Every failure (unknown passkey, missing user verification, replayed or invalid assertion, blocked or unconfirmed account) answers the same <c>signIn.failed</c> problem.
    /// </remarks>
    /// <param name="request">The passkey assertion.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="signInManager">Verifies the passkey assertion.</param>
    /// <param name="challengeCookie">The partial sign-in cookie.</param>
    /// <param name="antiforgery">Issues the antiforgery token for the new identity.</param>
    /// <param name="sessionOptions">The session lifetimes.</param>
    /// <param name="localization">The localization settings of the installation.</param>
    /// <param name="logger">Records why a passkey was refused, without personal data.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The assertion was accepted. The body says whether a TOTP code is still required and, once the session exists, holds the language and appearance of the account.</response>
    /// <response code="400">The sign-in failed (code <c>signIn.failed</c>) or the antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="429">Too many attempts (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Ok<SignInResponse>, ProblemHttpResult>> Handle(
        SignInWithPasskeyRequest request,
        IMessageBus bus,
        SignInManager<Account> signInManager,
        SignInChallengeCookie challengeCookie,
        IAntiforgery antiforgery,
        IOptions<SessionOptions> sessionOptions,
        IOptions<LocalizationOptions> localization,
        ILogger<SignInWithPasskeyRequest> logger,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(signInManager);
        ArgumentNullException.ThrowIfNull(challengeCookie);
        ArgumentNullException.ThrowIfNull(antiforgery);
        ArgumentNullException.ThrowIfNull(sessionOptions);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(httpContext);

        SignInWithPasskeyCommand? command = await CreateCommandAsync(request, signInManager, logger, httpContext).ConfigureAwait(false);

        if (command is null)
        {
            return ApiProblems.SignInFailed();
        }

        SignInWithPasskeyResult result = await bus.InvokeAsync<SignInWithPasskeyResult>(command, cancellationToken).ConfigureAwait(false);

        if (result.Outcome == SignInWithPasskeyOutcome.Failed)
        {
            return ApiProblems.SignInFailed();
        }

        if (result.Outcome == SignInWithPasskeyOutcome.TotpRequired)
        {
            challengeCookie.Write(httpContext.Response, result.ChallengeId!.Value, result.AccountId!.Value, result.ChallengeExpiresAt!.Value);
            AntiforgeryTokens.Issue(antiforgery, httpContext);

            return TypedResults.Ok(new SignInResponse(TotpRequired: true, Language: null, Appearance: null));
        }

        SessionSignIn.Complete(httpContext, antiforgery, sessionOptions.Value, result.SessionToken!, result.SessionId!.Value, result.AccountId!.Value);

        return TypedResults.Ok(new SignInResponse(TotpRequired: false, RequestLanguage.Resolve(localization.Value, result.Language), result.Appearance!.Value.ToString()));
    }

    private static async Task<SignInWithPasskeyCommand?> CreateCommandAsync(SignInWithPasskeyRequest request, SignInManager<Account> signInManager, ILogger logger, HttpContext httpContext)
    {
        PasskeyAssertionVerification verification = await PasskeyAssertion.VerifyAsync(request.Credential, signInManager, logger).ConfigureAwait(false);

        return verification.Assertion is not { User: { } user, Passkey: { } passkey }
            ? null
            : new SignInWithPasskeyCommand(
            user.Id,
            passkey,
            verification.ChallengeHash!,
            httpContext.Connection.RemoteIpAddress?.ToString(),
            httpContext.Request.Headers.UserAgent.ToString(),
            SessionCookie.ReadHash(httpContext.Request));
    }
}