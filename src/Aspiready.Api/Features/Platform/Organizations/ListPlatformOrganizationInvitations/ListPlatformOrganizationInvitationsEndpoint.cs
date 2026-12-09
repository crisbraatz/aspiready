using Aspiready.Api.Features.Organizations;
using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Common.Paging;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Platform.Organizations;
using Aspiready.Core.Features.Platform.Organizations.ListPlatformOrganizationInvitations;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Platform.Organizations.ListPlatformOrganizationInvitations;

internal static class ListPlatformOrganizationInvitationsEndpoint
{
    public static RouteGroupBuilder MapListPlatformOrganizationInvitations(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("{organizationId:guid}/invitations", Handle)
            .WithName("ListPlatformOrganizationInvitations")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    /// <summary>
    /// Lists the pending member invitations of an organization.
    /// </summary>
    /// <remarks>
    /// Only platform administrators can read it, whatever the status of the organization and without being a member. Pending invitations are listed, expired ones included and flagged, 20 per page, newest first. A page beyond the last returns the last page.
    /// The response is never stored by caches.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="page">The page number, starting at 1. Smaller values count as 1.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The requested page.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is not an active platform administrator (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The organization does not exist (code <c>organization.notFound</c>).</response>
    internal static async Task<Results<Ok<PlatformOrganizationInvitationsResponse>, ProblemHttpResult>> Handle(Guid organizationId, int? page, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        ListPlatformOrganizationInvitationsQuery query = new(session.AccountId, organizationId, page ?? 1);
        ListPlatformOrganizationInvitationsResult result = await bus.InvokeAsync<ListPlatformOrganizationInvitationsResult>(query, cancellationToken).ConfigureAwait(false);

        return result.Outcome == PlatformOrganizationQueryOutcome.Found
            ? TypedResults.Ok(ToResponse(result))
            : PlatformOrganizationQueryProblems.ToProblem(result.Outcome);
    }

    private static PlatformOrganizationInvitationsResponse ToResponse(ListPlatformOrganizationInvitationsResult result)
    {
        PlatformOrganizationInvitationResponse[] items =
        [
            .. result.Items.Select(item => new PlatformOrganizationInvitationResponse(item.InvitationId, item.Email, MembershipRoles.ToText(item.Role), item.SentAt, item.ExpiresAt, item.Expired)),
        ];

        return new PlatformOrganizationInvitationsResponse(items, result.Page, ListPaging.PageSize, result.Total);
    }
}