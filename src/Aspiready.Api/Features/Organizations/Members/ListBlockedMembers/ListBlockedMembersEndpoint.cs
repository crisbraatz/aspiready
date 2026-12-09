using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Organizations.Members;
using Aspiready.Core.Features.Organizations.Members.ListBlockedMembers;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Organizations.Members.ListBlockedMembers;

internal static class ListBlockedMembersEndpoint
{
    public static RouteGroupBuilder MapListBlockedMembers(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("{organizationId:guid}/blocked-members", Handle)
            .WithName("ListBlockedMembers")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    /// <summary>
    /// Lists the blocked members of an organization.
    /// </summary>
    /// <remarks>
    /// Only administrators of the organization can list blocked members, 20 per page ordered by name.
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
    internal static async Task<Results<Ok<MembersResponse>, ProblemHttpResult>> Handle(Guid organizationId, int? page, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        MemberPage result = await bus.InvokeAsync<MemberPage>(new ListBlockedMembersQuery(session.AccountId, organizationId, page ?? 1), cancellationToken).ConfigureAwait(false);

        return result.Outcome switch
        {
            MemberQueryOutcome.Found => TypedResults.Ok(MemberResponses.ToResponse(result)),
            MemberQueryOutcome.Forbidden => ApiProblems.Forbidden(),
            MemberQueryOutcome.OrganizationNotFound => ApiProblems.OrganizationNotFound(),
            MemberQueryOutcome.MembershipNotFound => ApiProblems.MembershipNotFound(),
            _ => throw new ArgumentOutOfRangeException(nameof(organizationId), result.Outcome, "Unknown member query outcome."),
        };
    }
}