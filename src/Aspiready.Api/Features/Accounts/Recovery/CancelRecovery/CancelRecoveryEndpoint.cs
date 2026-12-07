using Aspiready.Core.Features.Accounts.Recovery.CancelRecovery;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Recovery.CancelRecovery;

internal static class CancelRecoveryEndpoint
{
    public static RouteGroupBuilder MapCancelRecovery(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapDelete(string.Empty, Handle)
            .WithName("CancelRecovery")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Cancels the recovery so the person can start again.
    /// </summary>
    /// <remarks>
    /// Deletes the server-side recovery, including anything pending, and the recovery cookie. It succeeds even when there is nothing to cancel. The account is not changed.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="recoveryCookie">The recovery cookie.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The recovery no longer exists.</response>
    /// <response code="400">The antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="429">Too many requests (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<NoContent> Handle(IMessageBus bus, RecoveryCookie recoveryCookie, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(recoveryCookie);
        ArgumentNullException.ThrowIfNull(httpContext);

        RecoveryCookieState? state = recoveryCookie.Read(httpContext.Request);

        if (state is not null)
        {
            await bus.InvokeAsync(new CancelRecoveryCommand(state.RecoveryId, state.StateVersion), cancellationToken).ConfigureAwait(false);
        }

        RecoveryCookie.Delete(httpContext.Response);

        return TypedResults.NoContent();
    }
}