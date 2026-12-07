using System.Text.Json.Nodes;

using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Recovery.GetRecoveryPasskeySubject;
using Aspiready.Core.Features.Accounts.Recovery.IssueRecoveryPasskeyChallenge;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Recovery.CreateRecoveryPasskeyOptions;

internal static class CreateRecoveryPasskeyOptionsEndpoint
{
    public static RouteGroupBuilder MapCreateRecoveryPasskeyOptions(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/passkey-creation-options", Handle)
            .WithName("CreateRecoveryPasskeyOptions")
            .Produces<object>(StatusCodes.Status200OK, "application/json")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Creates the WebAuthn options for the new passkey of the account being recovered.
    /// </summary>
    /// <remarks>
    /// Requires an open recovery session. The options require user verification and a discoverable credential, and the user handle is the account id.
    /// The credentials the account already has are not listed as excluded, so the same authenticator can register again; the old passkeys stay in place until the recovery is completed.
    /// The browser passes the returned JSON to <c>PublicKeyCredential.parseCreationOptionsFromJSON</c> and then to <c>navigator.credentials.create</c>.
    /// The challenge can be used once and a new request replaces it.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="recoveryCookie">The recovery cookie.</param>
    /// <param name="signInManager">Creates the passkey options.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The WebAuthn creation options as JSON.</response>
    /// <response code="400">There is no open recovery session (code <c>recovery.invalid</c>) or the antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="429">Too many attempts (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<ContentHttpResult, ProblemHttpResult>> Handle(
        IMessageBus bus,
        RecoveryCookie recoveryCookie,
        SignInManager<Account> signInManager,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(recoveryCookie);
        ArgumentNullException.ThrowIfNull(signInManager);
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

        string optionsJson = await signInManager.MakePasskeyCreationOptionsAsync(new PasskeyUserEntity
        {
            Id = subject.AccountId.ToString(),
            Name = subject.Email,
            DisplayName = subject.Name,
        }).ConfigureAwait(false);

        string publicOptions = WithoutExcludedCredentials(optionsJson);
        string? challengeHash = WebAuthnChallengeHash.FromOptions(publicOptions);

        if (challengeHash is null)
        {
            return RecoveryCookie.Refuse(httpContext.Response);
        }

        IssueRecoveryPasskeyChallengeResult issued = await bus
            .InvokeAsync<IssueRecoveryPasskeyChallengeResult>(new IssueRecoveryPasskeyChallengeCommand(state.RecoveryId, state.StateVersion, challengeHash), cancellationToken)
            .ConfigureAwait(false);

        return issued.Issued ? TypedResults.Content(publicOptions, "application/json") : RecoveryCookie.Refuse(httpContext.Response);
    }

    private static string WithoutExcludedCredentials(string optionsJson)
    {
        JsonObject options = JsonNode.Parse(optionsJson)!.AsObject();

        _ = options.Remove("excludeCredentials");

        return options.ToJsonString();
    }
}