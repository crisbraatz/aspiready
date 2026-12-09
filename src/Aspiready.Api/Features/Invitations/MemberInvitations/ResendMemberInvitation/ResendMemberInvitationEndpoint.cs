using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Invitations.MemberInvitations;
using Aspiready.Core.Features.Invitations.MemberInvitations.ResendMemberInvitation;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Invitations.MemberInvitations.ResendMemberInvitation;

internal static class ResendMemberInvitationEndpoint
{
    public static RouteGroupBuilder MapResendMemberInvitation(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("{organizationId:guid}/invitations/{invitationId:guid}/resend", Handle)
            .WithName("ResendMemberInvitation")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Sends a pending member invitation again with a new link.
    /// </summary>
    /// <remarks>
    /// Only administrators of an active organization can resend. The previous link stops working at once and the new one is valid for 24 hours from creation. An invitation that expired unused can still be resent while it is listed as pending.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="invitationId">The identifier of the pending invitation.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The invitation was replaced and will be sent.</response>
    /// <response code="400">The antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is a member but not an administrator of the organization (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The organization does not exist, is not active or the account is not an active member (code <c>organization.notFound</c>), or the invitation does not exist in the organization (code <c>invitation.notFound</c>).</response>
    /// <response code="409">The invitation is no longer pending (code <c>invitation.notPending</c>) or changed while the request ran (code <c>invitation.changed</c>).</response>
    /// <response code="429">Too many invitations (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>). Nothing changed.</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(Guid organizationId, Guid invitationId, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        ResendMemberInvitationCommand command = new(session.AccountId, organizationId, invitationId, httpContext.Connection.RemoteIpAddress?.ToString());
        MemberInvitationResult result = await bus.InvokeAsync<MemberInvitationResult>(command, cancellationToken).ConfigureAwait(false);

        return result.Outcome == MemberInvitationOutcome.Succeeded ? TypedResults.NoContent() : MemberInvitationProblems.ToProblem(result.Outcome);
    }
}