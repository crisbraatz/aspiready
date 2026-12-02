using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Invitations.Acceptance;
using Aspiready.Core.Features.Invitations.Acceptance.ExchangeInvitationToken;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Invitations.Acceptance.ExchangeInvitationToken;

internal static class ExchangeInvitationTokenEndpoint
{
    public static RouteGroupBuilder MapExchangeInvitationToken(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/exchange", Handle)
            .WithName("ExchangeInvitationToken")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status410Gone)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Exchanges the invitation token for an acceptance session.
    /// </summary>
    /// <remarks>
    /// The token travels in the link fragment, so it never reaches a server log. The client posts it once and removes it from the address bar.
    /// On success the server sets the HttpOnly <c>__Host-aspiready-invitation</c> cookie and the later steps never carry the token again.
    /// Unknown, malformed, used and revoked tokens all return the same <c>invitation.invalid</c> answer.
    /// </remarks>
    /// <param name="request">The token from the link.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="acceptanceCookie">The acceptance cookie writer.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The token is valid. The summary shows the invited e-mail address and the expiry.</response>
    /// <response code="400">The token is not valid (code <c>invitation.invalid</c>) or the antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="410">The invitation has expired (code <c>invitation.expired</c>).</response>
    /// <response code="429">Too many attempts (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Ok<InvitationSummaryResponse>, ProblemHttpResult>> Handle(
        ExchangeInvitationTokenRequest request,
        IMessageBus bus,
        InvitationAcceptanceCookie acceptanceCookie,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(acceptanceCookie);
        ArgumentNullException.ThrowIfNull(httpContext);

        InvitationAccessResult result = await bus
            .InvokeAsync<InvitationAccessResult>(new ExchangeInvitationTokenCommand(request.Token), cancellationToken)
            .ConfigureAwait(false);

        if (result.Outcome == InvitationAccessOutcome.Expired)
        {
            return ApiProblems.InvitationExpired();
        }

        if (result.Outcome != InvitationAccessOutcome.Valid)
        {
            return ApiProblems.InvitationInvalid();
        }

        acceptanceCookie.Write(httpContext.Response, result.Summary!.InvitationId, result.TokenHash!, Guid.CreateVersion7());

        return TypedResults.Ok(new InvitationSummaryResponse(result.Summary.Email, result.Summary.ExpiresAt));
    }
}