using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.SignIn.CreateSignInOptions;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.SignIn.CreateSignInOptions;

internal static class CreateSignInOptionsEndpoint
{
    public static RouteGroupBuilder MapCreateSignInOptions(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/passkey-options", Handle)
            .WithName("CreateSignInOptions")
            .Produces<object>(StatusCodes.Status200OK, "application/json")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Creates the WebAuthn options for signing in with a discoverable passkey.
    /// </summary>
    /// <remarks>
    /// The options carry no list of allowed credentials, so they reveal nothing about which accounts exist, and they require user verification.
    /// The browser passes the returned JSON to <c>PublicKeyCredential.parseRequestOptionsFromJSON</c> and then to <c>navigator.credentials.get</c>.
    /// The challenge is stored on the server and can be used for one sign-in within five minutes; the ceremony state is also kept in a protected cookie.
    /// Requests are counted by the <c>SignInOptions</c> policy, separate from the <c>SignIn</c> policy, so loading the sign-in page does not spend the sign-in attempts.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="signInManager">Creates the passkey options.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The WebAuthn request options as JSON.</response>
    /// <response code="400">The antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="429">Too many attempts (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<ContentHttpResult, ProblemHttpResult>> Handle(
        IMessageBus bus,
        SignInManager<Account> signInManager,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(signInManager);

        string optionsJson = await signInManager.MakePasskeyRequestOptionsAsync(user: null).ConfigureAwait(false);
        string challengeHash = WebAuthnChallengeHash.FromOptions(optionsJson) ?? throw new InvalidOperationException("The passkey options carry no challenge.");

        await bus.InvokeAsync(new CreateSignInOptionsCommand(challengeHash), cancellationToken).ConfigureAwait(false);

        return TypedResults.Content(optionsJson, "application/json");
    }
}