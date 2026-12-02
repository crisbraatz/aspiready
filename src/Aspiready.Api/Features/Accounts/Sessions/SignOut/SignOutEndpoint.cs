using System.Security.Claims;

using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Accounts.Sessions.SignOut;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Sessions.SignOut;

internal static class SignOutEndpoint
{
    public static RouteGroupBuilder MapSignOut(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/sign-out", Handle)
            .WithName("SignOut")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return group;
    }

    /// <summary>
    /// Signs the account out of the current device.
    /// </summary>
    /// <remarks>
    /// Deletes the current session, clears the session cookie and issues an antiforgery token for the anonymous visitor that follows.
    /// The old cookie value no longer authenticates, even if someone kept a copy.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="antiforgery">Issues the anonymous antiforgery token.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The session was ended.</response>
    /// <response code="400">The antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(IMessageBus bus, IAntiforgery antiforgery, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(antiforgery);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        await bus
            .InvokeAsync(new SignOutCommand(session.AccountId, session.SessionId, httpContext.Connection.RemoteIpAddress?.ToString()), cancellationToken)
            .ConfigureAwait(false);

        SessionCookie.Delete(httpContext.Response);
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity());
        AntiforgeryTokens.Issue(antiforgery, httpContext);

        return TypedResults.NoContent();
    }
}