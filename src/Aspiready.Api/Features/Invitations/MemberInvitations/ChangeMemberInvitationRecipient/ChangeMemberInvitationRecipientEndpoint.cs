using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Invitations.MemberInvitations;
using Aspiready.Core.Features.Invitations.MemberInvitations.ChangeMemberInvitationRecipient;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Invitations.MemberInvitations.ChangeMemberInvitationRecipient;

internal static class ChangeMemberInvitationRecipientEndpoint
{
    public static RouteGroupBuilder MapChangeMemberInvitationRecipient(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPut("{organizationId:guid}/invitations/{invitationId:guid}", Handle)
            .WithName("ChangeMemberInvitationRecipient")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Changes the e-mail address of a pending member invitation.
    /// </summary>
    /// <remarks>
    /// Only administrators of an active organization can change the recipient. The previous link stops working at once and a new invitation, with the same role, is sent to the new address, valid for 24 hours from creation.
    /// The new address is checked like a new invitation: a pending invitation or an active or blocked membership refuses it.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="invitationId">The identifier of the pending invitation.</param>
    /// <param name="request">The new e-mail address.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The invitation was replaced and will be sent.</response>
    /// <response code="400">The e-mail address (code <c>invitation.email.format</c>) or the antiforgery token (code <c>antiforgery.invalid</c>) is not valid.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is a member but not an administrator of the organization (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The organization does not exist, is not active or the account is not an active member (code <c>organization.notFound</c>), or the invitation does not exist in the organization (code <c>invitation.notFound</c>).</response>
    /// <response code="409">The invitation is no longer pending (code <c>invitation.notPending</c>), the new address already has a pending invitation (code <c>invitation.alreadyPending</c>) or is already a member (code <c>membership.alreadyMember</c>), or the invitation changed while the request ran (code <c>invitation.changed</c>).</response>
    /// <response code="429">Too many invitations (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>). Nothing changed.</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(Guid organizationId, Guid invitationId, ChangeMemberInvitationRecipientRequest request, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        ChangeMemberInvitationRecipientCommand command = new(session.AccountId, organizationId, invitationId, request.Email ?? string.Empty, httpContext.Connection.RemoteIpAddress?.ToString());
        MemberInvitationResult result = await bus.InvokeAsync<MemberInvitationResult>(command, cancellationToken).ConfigureAwait(false);

        return result.Outcome == MemberInvitationOutcome.Succeeded ? TypedResults.NoContent() : MemberInvitationProblems.ToProblem(result.Outcome);
    }
}