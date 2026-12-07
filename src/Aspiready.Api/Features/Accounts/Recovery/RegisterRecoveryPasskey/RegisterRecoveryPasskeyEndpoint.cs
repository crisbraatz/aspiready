using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Recovery.GetRecoveryPasskeySubject;
using Aspiready.Core.Features.Accounts.Recovery.RegisterRecoveryPasskey;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Recovery.RegisterRecoveryPasskey;

internal static partial class RegisterRecoveryPasskeyEndpoint
{
    public static RouteGroupBuilder MapRegisterRecoveryPasskey(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/passkey", Handle)
            .WithName("RegisterRecoveryPasskey")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Verifies the new passkey and keeps it with the recovery until the recovery is completed.
    /// </summary>
    /// <remarks>
    /// The passkey must answer the challenge of the last creation options, verify the user and belong to the account being recovered, and must not be registered already.
    /// Nothing changes on the account yet: its current passkeys keep working. Registering again replaces the passkey that was kept before.
    /// </remarks>
    /// <param name="request">The credential created by the browser.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="recoveryCookie">The recovery cookie.</param>
    /// <param name="signInManager">Verifies the attestation.</param>
    /// <param name="logger">Records why a passkey was refused, without personal data.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The passkey was verified and kept.</response>
    /// <response code="400">The passkey could not be verified (code <c>recovery.passkeyFailed</c>), there is no open recovery session (code <c>recovery.invalid</c>) or the antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="429">Too many attempts (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(
        RegisterRecoveryPasskeyRequest request,
        IMessageBus bus,
        RecoveryCookie recoveryCookie,
        SignInManager<Account> signInManager,
        ILogger<RegisterRecoveryPasskeyRequest> logger,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(recoveryCookie);
        ArgumentNullException.ThrowIfNull(signInManager);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(httpContext);

        RecoveryCookieState? state = recoveryCookie.Read(httpContext.Request);

        if (state is null)
        {
            return RecoveryCookie.Refuse(httpContext.Response);
        }

        GetRecoveryPasskeySubjectResult subject = await bus
            .InvokeAsync<GetRecoveryPasskeySubjectResult>(new GetRecoveryPasskeySubjectQuery(state.RecoveryId, state.StateVersion), cancellationToken)
            .ConfigureAwait(false);

        if (subject.Outcome != GetRecoveryPasskeySubjectOutcome.Found)
        {
            return RecoveryCookie.Refuse(httpContext.Response);
        }

        string? challengeHash = PasskeyAssertion.IsUsable(request.Credential) ? WebAuthnChallengeHash.FromCredential(request.Credential) : null;
        UserPasskeyInfo? passkey = challengeHash is null ? null : await VerifyPasskeyAsync(request.Credential, subject, signInManager, logger).ConfigureAwait(false);

        if (passkey is null)
        {
            return ApiProblems.RecoveryPasskeyFailed();
        }

        RegisterRecoveryPasskeyCommand command = new(state.RecoveryId, state.StateVersion, subject.AccountId, challengeHash!, passkey);
        RegisterRecoveryPasskeyResult result = await bus.InvokeAsync<RegisterRecoveryPasskeyResult>(command, cancellationToken).ConfigureAwait(false);

        return ToResponse(result, httpContext);
    }

    private static Results<NoContent, ProblemHttpResult> ToResponse(RegisterRecoveryPasskeyResult result, HttpContext httpContext)
    {
        return result.Outcome switch
        {
            RegisterRecoveryPasskeyOutcome.Registered => TypedResults.NoContent(),
            RegisterRecoveryPasskeyOutcome.PasskeyRefused => ApiProblems.RecoveryPasskeyFailed(),
            RegisterRecoveryPasskeyOutcome.Invalid => RecoveryCookie.Refuse(httpContext.Response),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Unknown recovery passkey outcome."),
        };
    }

    private static async Task<UserPasskeyInfo?> VerifyPasskeyAsync(string credential, GetRecoveryPasskeySubjectResult subject, SignInManager<Account> signInManager, ILogger logger)
    {
        PasskeyAttestationResult attestation;

        try
        {
            attestation = await signInManager.PerformPasskeyAttestationAsync(credential).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            LogPasskeyRefused(logger, "no_ceremony");

            return null;
        }

        if (!attestation.Succeeded)
        {
            LogPasskeyRefused(logger, "attestation_rejected");
        }

        bool isOwnedByAccount = attestation.Succeeded && string.Equals(attestation.UserEntity?.Id, subject.AccountId.ToString(), StringComparison.Ordinal);

        return isOwnedByAccount && attestation.Passkey?.IsUserVerified == true ? attestation.Passkey : null;
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Recovery passkey refused: {Reason}")]
    private static partial void LogPasskeyRefused(ILogger logger, string reason);
}