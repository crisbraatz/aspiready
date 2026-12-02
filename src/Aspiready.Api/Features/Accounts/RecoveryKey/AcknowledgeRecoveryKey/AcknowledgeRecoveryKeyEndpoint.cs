using System.Security.Claims;

using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Accounts.RecoveryKey.AcknowledgeRecoveryKey;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.RecoveryKey.AcknowledgeRecoveryKey;

internal static class AcknowledgeRecoveryKeyEndpoint
{
    public static RouteGroupBuilder MapAcknowledgeRecoveryKey(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/recovery-key/acknowledgment", Handle)
            .WithName("AcknowledgeRecoveryKey")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return group;
    }

    /// <summary>
    /// Records that the signed-in account saved its recovery key.
    /// </summary>
    /// <remarks>
    /// The first call stores the time and an audit entry. Repeating it changes nothing and still returns 204.
    /// Use the antiforgery token issued with the acceptance response: tokens are bound to the signed-in identity.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The acknowledgment is recorded.</response>
    /// <response code="400">The antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        if (!Guid.TryParse(httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), out Guid accountId))
        {
            return ApiProblems.AuthenticationRequired();
        }

        AcknowledgeRecoveryKeyResult result = await bus
            .InvokeAsync<AcknowledgeRecoveryKeyResult>(new AcknowledgeRecoveryKeyCommand(accountId, httpContext.Connection.RemoteIpAddress?.ToString()), cancellationToken)
            .ConfigureAwait(false);

        return result.Outcome == AcknowledgeRecoveryKeyOutcome.AccountNotFound ? ApiProblems.AuthenticationRequired() : TypedResults.NoContent();
    }
}