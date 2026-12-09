using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Invitations.Acceptance.JoinOrganization;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Invitations.Acceptance.JoinOrganization;

internal static class JoinOrganizationEndpoint
{
    public static RouteGroupBuilder MapJoinOrganization(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/current/membership", Handle)
            .WithName("JoinOrganization")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status410Gone)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Makes the signed-in account a member of the organization the invitation is for, with the role the invitation carries.
    /// </summary>
    /// <remarks>
    /// For people who already have an account. The request needs the acceptance cookie set by the token exchange and a signed-in session.
    /// The session account must be the account of the invited e-mail address; any other account is refused with <c>invitation.wrongAccount</c> and the answer never reveals the invited address.
    /// In one transaction the membership is added or, for a removed member, restored with the role of the invitation, the invitation is consumed and the audit entries are written.
    /// Platform grants are never changed.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="acceptanceCookie">The acceptance cookie.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The account administers the organization now. The body holds its identifier.</response>
    /// <response code="400">There is no acceptance session, the invitation is not valid for membership (code <c>invitation.invalid</c>) or the antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The signed-in account is not the invited one (code <c>invitation.wrongAccount</c>).</response>
    /// <response code="409">The account is already an active or blocked member of the organization (code <c>membership.alreadyMember</c>). The invitation stays pending.</response>
    /// <response code="410">The invitation has expired (code <c>invitation.expired</c>).</response>
    /// <response code="429">Too many attempts (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Ok<JoinOrganizationResponse>, ProblemHttpResult>> Handle(
        IMessageBus bus,
        InvitationAcceptanceCookie acceptanceCookie,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(acceptanceCookie);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        InvitationAcceptanceState? state = acceptanceCookie.Read(httpContext.Request);

        if (state is null)
        {
            return ApiProblems.InvitationInvalid();
        }

        JoinOrganizationCommand command = new(state.InvitationId, state.TokenHash, session.AccountId, httpContext.Connection.RemoteIpAddress?.ToString());
        JoinOrganizationResult result = await bus.InvokeAsync<JoinOrganizationResult>(command, cancellationToken).ConfigureAwait(false);

        if (result.Outcome == JoinOrganizationOutcome.Joined)
        {
            InvitationAcceptanceCookie.Delete(httpContext.Response);

            return TypedResults.Ok(new JoinOrganizationResponse(result.OrganizationId!.Value));
        }

        return result.Outcome switch
        {
            JoinOrganizationOutcome.Expired => ApiProblems.InvitationExpired(),
            JoinOrganizationOutcome.WrongAccount => ApiProblems.InvitationWrongAccount(),
            JoinOrganizationOutcome.AlreadyMember => ApiProblems.MembershipAlreadyMember(),
            JoinOrganizationOutcome.Invalid or JoinOrganizationOutcome.Joined => ApiProblems.InvitationInvalid(),
            _ => ApiProblems.InvitationInvalid(),
        };
    }
}