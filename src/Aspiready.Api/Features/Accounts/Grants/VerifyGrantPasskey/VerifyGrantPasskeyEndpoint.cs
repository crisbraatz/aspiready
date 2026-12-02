using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Grants.VerifyGrantPasskey;
using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Grants.VerifyGrantPasskey;

internal static class VerifyGrantPasskeyEndpoint
{
    public static RouteGroupBuilder MapVerifyGrantPasskey(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/{grantId:guid}/passkey", Handle)
            .WithName("VerifyGrantPasskey")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Verifies the passkey of a grant ceremony.
    /// </summary>
    /// <remarks>
    /// The assertion must come from a passkey of the signed-in account, with user verification, for the challenge issued to this grant; the challenge is consumed, so an assertion cannot be replayed.
    /// Any other assertion marks the grant as failed and a new grant is needed.
    /// Without TOTP the grant becomes ready to use and the audit entry is written; with TOTP the client continues at the code endpoint.
    /// </remarks>
    /// <param name="grantId">The grant started by the grants endpoint.</param>
    /// <param name="request">The passkey assertion.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="signInManager">Verifies the passkey assertion.</param>
    /// <param name="logger">Records why a passkey was refused, without personal data.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The passkey was accepted. The body says whether a TOTP code is still required.</response>
    /// <response code="400">The ceremony failed and the grant is discarded (code <c>grant.ceremonyFailed</c>) or the antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The grant is unknown, belongs to another account, expired or is not waiting for a passkey (code <c>grant.invalid</c>).</response>
    /// <response code="429">Too many attempts (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Ok<GrantStepResponse>, ProblemHttpResult>> Handle(
        Guid grantId,
        VerifyGrantPasskeyRequest request,
        IMessageBus bus,
        SignInManager<Account> signInManager,
        ILogger<VerifyGrantPasskeyRequest> logger,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(signInManager);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        VerifyGrantPasskeyCommand command = await CreateCommandAsync(session.AccountId, grantId, request, signInManager, logger, httpContext).ConfigureAwait(false);

        VerifyGrantPasskeyResult result = await bus.InvokeAsync<VerifyGrantPasskeyResult>(command, cancellationToken).ConfigureAwait(false);

        return ToResponse(result);
    }

    private static Results<Ok<GrantStepResponse>, ProblemHttpResult> ToResponse(VerifyGrantPasskeyResult result)
    {
        return result.Outcome switch
        {
            VerifyGrantPasskeyOutcome.Verified => TypedResults.Ok(new GrantStepResponse(result.TotpRequired)),
            VerifyGrantPasskeyOutcome.CeremonyFailed => ApiProblems.GrantCeremonyFailed(),
            VerifyGrantPasskeyOutcome.Invalid => ApiProblems.GrantInvalid(),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Unknown grant passkey outcome."),
        };
    }

    private static async Task<VerifyGrantPasskeyCommand> CreateCommandAsync(
        Guid accountId,
        Guid grantId,
        VerifyGrantPasskeyRequest request,
        SignInManager<Account> signInManager,
        ILogger logger,
        HttpContext httpContext)
    {
        string? clientAddress = httpContext.Connection.RemoteIpAddress?.ToString();
        PasskeyAssertionVerification verification = await PasskeyAssertion.VerifyAsync(request.Credential, signInManager, logger).ConfigureAwait(false);

        return verification.Assertion is { User: { } user, Passkey: { } passkey }
            ? new VerifyGrantPasskeyCommand(accountId, grantId, passkey, user.Id, verification.ChallengeHash, clientAddress)
            : new VerifyGrantPasskeyCommand(accountId, grantId, Passkey: null, AssertedAccountId: null, verification.ChallengeHash, clientAddress);
    }
}