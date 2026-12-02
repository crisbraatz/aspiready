using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Grants.VerifyGrantCode;
using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Grants.VerifyGrantCode;

internal static class VerifyGrantCodeEndpoint
{
    public static RouteGroupBuilder MapVerifyGrantCode(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/{grantId:guid}/code", Handle)
            .WithName("VerifyGrantCode")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Verifies the TOTP code of a grant ceremony.
    /// </summary>
    /// <remarks>
    /// Only valid after the passkey step of an account with TOTP enabled. A correct code that was not used before makes the grant ready to use and writes the audit entry.
    /// A wrong or already used code counts as an attempt; the fifth wrong code fails the grant, and the response then reports zero attempts remaining.
    /// A code that is not six digits is rejected with <c>totp.code.format</c> and is not counted.
    /// </remarks>
    /// <param name="grantId">The grant started by the grants endpoint.</param>
    /// <param name="request">The code.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The grant is ready to use.</response>
    /// <response code="400">The code is wrong or already used (code <c>totp.codeInvalid</c> with <c>attemptsRemaining</c>), it is not six digits (code <c>totp.code.format</c>) or the antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The grant is unknown, belongs to another account, expired, failed or is not waiting for a code (code <c>grant.invalid</c>).</response>
    /// <response code="429">Too many attempts for this account or address (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(Guid grantId, VerifyGrantCodeRequest request, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        VerifyGrantCodeResult result = await bus
            .InvokeAsync<VerifyGrantCodeResult>(new VerifyGrantCodeCommand(session.AccountId, grantId, request.Code, httpContext.Connection.RemoteIpAddress?.ToString()), cancellationToken)
            .ConfigureAwait(false);

        return ToResponse(result);
    }

    private static Results<NoContent, ProblemHttpResult> ToResponse(VerifyGrantCodeResult result)
    {
        return result.Outcome switch
        {
            VerifyGrantCodeOutcome.Granted => TypedResults.NoContent(),
            VerifyGrantCodeOutcome.CodeMalformed => ApiProblems.TotpCodeFormat(),
            VerifyGrantCodeOutcome.CodeInvalid => ApiProblems.TotpCodeInvalid(result.AttemptsRemaining),
            VerifyGrantCodeOutcome.Invalid => ApiProblems.GrantInvalid(),
            _ => throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Unknown grant code outcome."),
        };
    }
}