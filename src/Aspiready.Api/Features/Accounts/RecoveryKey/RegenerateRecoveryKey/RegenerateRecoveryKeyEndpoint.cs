using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.RecoveryKey.RegenerateRecoveryKey;
using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.RecoveryKey.RegenerateRecoveryKey;

internal static class RegenerateRecoveryKeyEndpoint
{
    public static RouteGroupBuilder MapRegenerateRecoveryKey(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/recovery-key", Handle)
            .WithName("RegenerateRecoveryKey")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return group;
    }

    /// <summary>
    /// Replaces the recovery key of the signed-in account.
    /// </summary>
    /// <remarks>
    /// Needs a ready grant for <c>recoveryKey.regenerate</c>, which is consumed. The old key stops working immediately and the new key is returned once; only its hash is stored.
    /// The key counts as not acknowledged until the acknowledgment endpoint is called again. Every session stays signed in, the audit entry is written and the notification e-mail is queued.
    /// The response is never stored by caches.
    /// </remarks>
    /// <param name="request">The grant.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="201">The new recovery key.</response>
    /// <response code="400">The antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The grant is missing (code <c>grant.required</c>) or is unknown, expired, not ready, used, of another account or for another action (code <c>grant.invalid</c>).</response>
    internal static async Task<Results<Created<RegenerateRecoveryKeyResponse>, ProblemHttpResult>> Handle(RegenerateRecoveryKeyRequest request, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        if (request.GrantId is not { } grantId || grantId == Guid.Empty)
        {
            return ApiProblems.GrantRequired();
        }

        RegenerateRecoveryKeyCommand command = new(session.AccountId, grantId, httpContext.Connection.RemoteIpAddress?.ToString());
        RegenerateRecoveryKeyResult result = await bus.InvokeAsync<RegenerateRecoveryKeyResult>(command, cancellationToken).ConfigureAwait(false);

        return result.Outcome == RegenerateRecoveryKeyOutcome.Regenerated
            ? TypedResults.Created(uri: (string?)null, new RegenerateRecoveryKeyResponse(result.RecoveryKey!))
            : ApiProblems.GrantInvalid();
    }
}