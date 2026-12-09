using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Invitations.MemberInvitations;
using Aspiready.Core.Features.Invitations.MemberInvitations.CancelMemberInvitation;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Invitations.MemberInvitations.CancelMemberInvitation;

internal static class CancelMemberInvitationEndpoint
{
    public static RouteGroupBuilder MapCancelMemberInvitation(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapDelete("{organizationId:guid}/invitations/{invitationId:guid}", Handle)
            .WithName("CancelMemberInvitation")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return group;
    }

    /// <summary>
    /// Cancels a pending member invitation.
    /// </summary>
    /// <remarks>
    /// Only administrators of an active organization can cancel. The link stops working at once.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="invitationId">The identifier of the pending invitation.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The invitation was cancelled.</response>
    /// <response code="400">The antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is a member but not an administrator of the organization (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The organization does not exist, is not active or the account is not an active member (code <c>organization.notFound</c>), or the invitation does not exist in the organization (code <c>invitation.notFound</c>).</response>
    /// <response code="409">The invitation is no longer pending (code <c>invitation.notPending</c>) or changed while the request ran (code <c>invitation.changed</c>).</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(Guid organizationId, Guid invitationId, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        CancelMemberInvitationCommand command = new(session.AccountId, organizationId, invitationId, httpContext.Connection.RemoteIpAddress?.ToString());
        MemberInvitationResult result = await bus.InvokeAsync<MemberInvitationResult>(command, cancellationToken).ConfigureAwait(false);

        return result.Outcome == MemberInvitationOutcome.Succeeded ? TypedResults.NoContent() : MemberInvitationProblems.ToProblem(result.Outcome);
    }
}