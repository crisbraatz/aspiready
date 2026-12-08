using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Security.GetAccountSecurity;
using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Security.GetAccountSecurity;

internal static class GetAccountSecurityEndpoint
{
    public static RouteGroupBuilder MapGetAccountSecurity(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("/security", Handle)
            .WithName("GetAccountSecurity")
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return group;
    }

    /// <summary>
    /// Returns the security summary of the signed-in account.
    /// </summary>
    /// <remarks>
    /// The name and e-mail address belong to the signed-in account itself. The response is never stored by caches.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The summary of the account.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    internal static async Task<Results<Ok<AccountSecurityResponse>, ProblemHttpResult>> Handle(IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        GetAccountSecurityResult result = await bus
            .InvokeAsync<GetAccountSecurityResult>(new GetAccountSecurityQuery(session.AccountId), cancellationToken)
            .ConfigureAwait(false);

        return result.Outcome == GetAccountSecurityOutcome.Found
            ? TypedResults.Ok(new AccountSecurityResponse(result.Name!, result.Email!, result.TotpEnabled, result.RecoveryKeyCreatedAt, result.RecoveryKeyAcknowledged, result.IsPlatformAdministrator))
            : ApiProblems.AuthenticationRequired();
    }
}