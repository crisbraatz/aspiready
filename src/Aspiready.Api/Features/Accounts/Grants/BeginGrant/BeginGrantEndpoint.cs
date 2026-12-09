using System.Text.Json;

using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Grants.BeginGrant;
using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Grants.BeginGrant;

internal static class BeginGrantEndpoint
{
    public static RouteGroupBuilder MapBeginGrant(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost(string.Empty, Handle)
            .WithName("BeginGrant")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Starts a grant for a sensitive operation.
    /// </summary>
    /// <remarks>
    /// A grant proves that the person is present: a fresh passkey ceremony with user verification, restricted to the passkeys of the signed-in account, plus a TOTP code when TOTP is enabled.
    /// For <c>platformAdministrator.grant</c> and <c>platformAdministrator.revoke</c> the resource is the identifier of the target account, as a GUID.
    /// It is valid for five minutes, can be used once and is bound to the account, the action, the resource and the organization (none for now).
    /// The challenge of the returned options is stored on the server and can be used by this grant only, once.
    /// </remarks>
    /// <param name="request">The action and the optional resource.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="userManager">Finds the account the options are created for.</param>
    /// <param name="signInManager">Creates the passkey options.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="201">The grant was started. The body holds its id and the passkey options.</response>
    /// <response code="400">The action or the resource is invalid (code <c>validation.failed</c>) or the antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The action is <c>platformAdministrator.grant</c> or <c>platformAdministrator.revoke</c> and the account is not an active platform administrator (code <c>authorization.forbidden</c>).</response>
    /// <response code="409">TOTP is already enabled for <c>totp.enable</c> (code <c>totp.alreadyEnabled</c>) or not enabled for <c>totp.disable</c> (code <c>totp.notEnabled</c>).</response>
    /// <response code="429">Too many attempts (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Created<BeginGrantResponse>, ProblemHttpResult>> Handle(
        BeginGrantRequest request,
        IMessageBus bus,
        UserManager<Account> userManager,
        SignInManager<Account> signInManager,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(userManager);
        ArgumentNullException.ThrowIfNull(signInManager);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);
        Account? account = session is null ? null : await userManager.FindByIdAsync(session.AccountId.ToString()).ConfigureAwait(false);

        if (account is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        string optionsJson = await signInManager.MakePasskeyRequestOptionsAsync(account).ConfigureAwait(false);
        string challengeHash = WebAuthnChallengeHash.FromOptions(optionsJson) ?? throw new InvalidOperationException("The passkey options carry no challenge.");

        BeginGrantResult result = await bus
            .InvokeAsync<BeginGrantResult>(new BeginGrantCommand(account.Id, request.Action, request.ResourceId, challengeHash), cancellationToken)
            .ConfigureAwait(false);

        return ToResponse(result, optionsJson);
    }

    private static Results<Created<BeginGrantResponse>, ProblemHttpResult> ToResponse(BeginGrantResult result, string optionsJson)
    {
        return result.Outcome switch
        {
            BeginGrantOutcome.Created => TypedResults.Created(uri: (string?)null, new BeginGrantResponse(result.GrantId!.Value, JsonSerializer.Deserialize<JsonElement>(optionsJson))),
            BeginGrantOutcome.AlreadyEnabled => ApiProblems.TotpAlreadyEnabled(),
            BeginGrantOutcome.NotEnabled => ApiProblems.TotpNotEnabled(),
            BeginGrantOutcome.Forbidden => ApiProblems.Forbidden(),
            BeginGrantOutcome.AccountNotFound => ApiProblems.AuthenticationRequired(),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Unknown grant outcome."),
        };
    }
}