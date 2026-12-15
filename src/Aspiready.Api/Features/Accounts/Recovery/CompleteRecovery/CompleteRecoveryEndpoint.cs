using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Accounts.Recovery.CompleteRecovery;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

using Wolverine;

using SessionOptions = Aspiready.Core.Features.Accounts.Sessions.SessionOptions;

namespace Aspiready.Api.Features.Accounts.Recovery.CompleteRecovery;

internal static class CompleteRecoveryEndpoint
{
    public static RouteGroupBuilder MapCompleteRecovery(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/completion", Handle)
            .WithName("CompleteRecovery")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Completes the recovery: replaces the credentials of the account, signs the person in and returns a new recovery key.
    /// </summary>
    /// <remarks>
    /// Requires an open recovery session with a registered passkey and, when the account has TOTP, a confirmed new authenticator key.
    /// In one transaction every previous passkey is removed and the new one stored, the authenticator key is replaced when applicable, the recovery key is rotated, every session, pending sign-in step and grant of the account ends, every recovery of the account is deleted and a new session starts.
    /// The audit entry is written and the notification e-mail is queued. The session cookie is issued, the recovery cookie is removed and the new recovery key appears only in this response, which is never cached.
    /// A forced failure changes nothing.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="recoveryCookie">The recovery cookie.</param>
    /// <param name="antiforgery">Issues the antiforgery token after the session starts.</param>
    /// <param name="sessionOptions">The session cookie options.</param>
    /// <param name="localization">The localization settings of the installation.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="201">The recovery is complete. The body holds the new recovery key, the language and appearance of the account, and the new session cookie is set.</response>
    /// <response code="400">There is no open recovery session or the account cannot be recovered (code <c>recovery.invalid</c>) or the antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="409">The new passkey, or the confirmed new authenticator key of an account with TOTP, is still missing (code <c>recovery.incomplete</c>). Nothing was changed.</response>
    /// <response code="429">Too many requests (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Created<CompleteRecoveryResponse>, ProblemHttpResult>> Handle(
        IMessageBus bus,
        RecoveryCookie recoveryCookie,
        IAntiforgery antiforgery,
        IOptions<SessionOptions> sessionOptions,
        IOptions<LocalizationOptions> localization,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(recoveryCookie);
        ArgumentNullException.ThrowIfNull(antiforgery);
        ArgumentNullException.ThrowIfNull(sessionOptions);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(httpContext);

        RecoveryCookieState? state = recoveryCookie.Read(httpContext.Request);

        if (state is null)
        {
            return RecoveryCookie.Refuse(httpContext.Response);
        }

        CompleteRecoveryCommand command = new(
            state.RecoveryId,
            state.StateVersion,
            httpContext.Connection.RemoteIpAddress?.ToString(),
            httpContext.Request.Headers.UserAgent.ToString(),
            SessionCookie.ReadHash(httpContext.Request));

        CompleteRecoveryResult result = await bus.InvokeAsync<CompleteRecoveryResult>(command, cancellationToken).ConfigureAwait(false);

        return ToResponse(result, antiforgery, sessionOptions.Value, localization.Value, httpContext);
    }

    private static Results<Created<CompleteRecoveryResponse>, ProblemHttpResult> ToResponse(CompleteRecoveryResult result, IAntiforgery antiforgery, SessionOptions sessionOptions, LocalizationOptions localization, HttpContext httpContext)
    {
        return result.Outcome switch
        {
            CompleteRecoveryOutcome.Completed => Complete(result, antiforgery, sessionOptions, localization, httpContext),
            CompleteRecoveryOutcome.Incomplete => ApiProblems.RecoveryIncomplete(),
            CompleteRecoveryOutcome.Invalid => RecoveryCookie.Refuse(httpContext.Response),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Unknown recovery completion outcome."),
        };
    }

    private static Created<CompleteRecoveryResponse> Complete(CompleteRecoveryResult result, IAntiforgery antiforgery, SessionOptions sessionOptions, LocalizationOptions localization, HttpContext httpContext)
    {
        SessionSignIn.Complete(httpContext, antiforgery, sessionOptions, result.SessionToken!, result.SessionId!.Value, result.AccountId!.Value);
        RecoveryCookie.Delete(httpContext.Response);

        return TypedResults.Created(uri: (string?)null, new CompleteRecoveryResponse(result.RecoveryKey!, RequestLanguage.Resolve(localization, result.Language), result.Appearance!.Value.ToString()));
    }
}