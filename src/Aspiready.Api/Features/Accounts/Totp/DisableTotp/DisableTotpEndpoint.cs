using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Accounts.Totp.DisableTotp;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Totp.DisableTotp;

internal static class DisableTotpEndpoint
{
    public static RouteGroupBuilder MapDisableTotp(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/disable", Handle)
            .WithName("DisableTotp")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return group;
    }

    /// <summary>
    /// Turns TOTP off for the signed-in account.
    /// </summary>
    /// <remarks>
    /// Needs a ready grant for <c>totp.disable</c>, which is consumed. The authenticator key is removed, every session stays signed in, the audit entry is written and the notification e-mail is queued.
    /// The next sign-in asks for the passkey only.
    /// </remarks>
    /// <param name="request">The grant.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">TOTP is off.</response>
    /// <response code="400">The antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The grant is missing (code <c>grant.required</c>) or is unknown, expired, not ready, used, of another account or for another action (code <c>grant.invalid</c>).</response>
    /// <response code="409">TOTP is not enabled (code <c>totp.notEnabled</c>).</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(DisableTotpRequest request, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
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

        DisableTotpCommand command = new(session.AccountId, grantId, httpContext.Connection.RemoteIpAddress?.ToString());
        DisableTotpOutcome outcome = await bus.InvokeAsync<DisableTotpOutcome>(command, cancellationToken).ConfigureAwait(false);

        return ToResponse(outcome);
    }

    private static Results<NoContent, ProblemHttpResult> ToResponse(DisableTotpOutcome outcome)
    {
        return outcome switch
        {
            DisableTotpOutcome.Disabled => TypedResults.NoContent(),
            DisableTotpOutcome.NotEnabled => ApiProblems.TotpNotEnabled(),
            DisableTotpOutcome.GrantInvalid => ApiProblems.GrantInvalid(),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown disable outcome."),
        };
    }
}