using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Organizations.Members;
using Aspiready.Core.Features.Organizations.Members.ListMembers;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Organizations.Members.ListMembers;

internal static class ListMembersEndpoint
{
    public static RouteGroupBuilder MapListMembers(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("{organizationId:guid}/members", Handle)
            .WithName("ListMembers")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    /// <summary>
    /// Lists the active members of an organization.
    /// </summary>
    /// <remarks>
    /// Every active member of an active organization can list its members, 20 per page ordered by name. Blocked and removed members are not listed.
    /// The response is never stored by caches.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="page">The page number, starting at 1. Smaller values count as 1.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The requested page.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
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

        MemberPage result = await bus.InvokeAsync<MemberPage>(new ListMembersQuery(session.AccountId, organizationId, page ?? 1), cancellationToken).ConfigureAwait(false);

        return result.Outcome == MemberQueryOutcome.Found ? TypedResults.Ok(MemberResponses.ToResponse(result)) : ApiProblems.OrganizationNotFound();
    }
}