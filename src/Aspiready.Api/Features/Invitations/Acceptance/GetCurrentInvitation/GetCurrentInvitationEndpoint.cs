using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Invitations.Acceptance;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Invitations.Acceptance.GetCurrentInvitation;

internal static class GetCurrentInvitationEndpoint
{
    public static RouteGroupBuilder MapGetCurrentInvitation(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("/current", Handle)
            .WithName("GetCurrentInvitation")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status410Gone)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Gets the invitation the visitor is accepting.
    /// </summary>
    /// <remarks>
    /// Reads the acceptance cookie set by the token exchange and checks it against the stored invitation again.
    /// The client calls it after a reload or a language switch to find the right step.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="acceptanceCookie">The acceptance cookie reader.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The invitation is still valid.</response>
    /// <response code="400">There is no acceptance session or the invitation is no longer valid (code <c>invitation.invalid</c>).</response>
    /// <response code="410">The invitation has expired (code <c>invitation.expired</c>).</response>
    /// <response code="429">Too many attempts (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Ok<InvitationSummaryResponse>, ProblemHttpResult>> Handle(
        IMessageBus bus,
        InvitationAcceptanceCookie acceptanceCookie,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(acceptanceCookie);
        ArgumentNullException.ThrowIfNull(httpContext);

        InvitationAcceptanceState? state = acceptanceCookie.Read(httpContext.Request);

        if (state is null)
        {
            return ApiProblems.InvitationInvalid();
        }

        InvitationAccessResult access = await CurrentInvitation.LoadAsync(bus, state, cancellationToken).ConfigureAwait(false);
        ProblemHttpResult? problem = CurrentInvitation.ToProblem(access);

        return problem is not null ? problem : TypedResults.Ok(new InvitationSummaryResponse(access.Summary!.Email, access.Summary.ExpiresAt));
    }
}