using Aspiready.Api.Features.Organizations;
using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Invitations.MemberInvitations;
using Aspiready.Core.Features.Invitations.MemberInvitations.ListPendingMemberInvitations;
using Aspiready.Core.Features.Organizations.Members;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Invitations.MemberInvitations.ListPendingMemberInvitations;

internal static class ListPendingMemberInvitationsEndpoint
{
    public static RouteGroupBuilder MapListPendingMemberInvitations(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("{organizationId:guid}/invitations", Handle)
            .WithName("ListPendingMemberInvitations")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    /// <summary>
    /// Lists the pending member invitations of an organization, newest first.
    /// </summary>
    /// <remarks>
    /// Only administrators of an active organization can list invitations, 20 per page. An invitation whose link expired unused stays listed as expired until it is resent, changed or cancelled. Accepted, cancelled and replaced invitations are not listed.
    /// The response is never stored by caches.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="page">The page number, starting at 1. Smaller values count as 1.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The requested page.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is a member but not an administrator of the organization (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The organization does not exist, is not active or the account is not an active member (code <c>organization.notFound</c>).</response>
    internal static async Task<Results<Ok<PendingMemberInvitationsResponse>, ProblemHttpResult>> Handle(Guid organizationId, int? page, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        ListPendingMemberInvitationsResult result = await bus
            .InvokeAsync<ListPendingMemberInvitationsResult>(new ListPendingMemberInvitationsQuery(session.AccountId, organizationId, page ?? 1), cancellationToken)
            .ConfigureAwait(false);

        if (result.Outcome != MemberInvitationOutcome.Succeeded)
        {
            return MemberInvitationProblems.ToProblem(result.Outcome);
        }

        PendingMemberInvitationResponse[] items = [.. result.Items.Select(invitation => new PendingMemberInvitationResponse(invitation.InvitationId, invitation.Email, MembershipRoles.ToText(invitation.Role), invitation.SentAt, invitation.ExpiresAt, invitation.Expired))];

        return TypedResults.Ok(new PendingMemberInvitationsResponse(items, result.Page, MemberPaging.PageSize, result.Total));
    }
}