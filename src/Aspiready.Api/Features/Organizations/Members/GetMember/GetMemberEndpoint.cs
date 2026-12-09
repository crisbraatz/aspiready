using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Organizations.Members;
using Aspiready.Core.Features.Organizations.Members.GetMember;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Organizations.Members.GetMember;

internal static class GetMemberEndpoint
{
    public static RouteGroupBuilder MapGetMember(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("{organizationId:guid}/members/{accountId:guid}", Handle)
            .WithName("GetMember")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    /// <summary>
    /// Gets the detail of a member of an organization.
    /// </summary>
    /// <remarks>
    /// Every active member of an active organization can open the detail of an active member. A blocked member is visible to administrators only; a removed member is never visible.
    /// The <c>version</c> is the value for the <c>If-Match</c> header of the management routes. The response is never stored by caches.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="accountId">The identifier of the member account.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The member.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="404">The organization does not exist, is not active or the account is not an active member (code <c>organization.notFound</c>), or the member does not exist in the organization or is not visible to the account (code <c>membership.notFound</c>).</response>
    internal static async Task<Results<Ok<MemberDetailResponse>, ProblemHttpResult>> Handle(Guid organizationId, Guid accountId, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        MemberDetailResult result = await bus.InvokeAsync<MemberDetailResult>(new GetMemberQuery(session.AccountId, organizationId, accountId), cancellationToken).ConfigureAwait(false);

        return result.Outcome switch
        {
            MemberQueryOutcome.Found => TypedResults.Ok(MemberResponses.ToResponse(result)),
            MemberQueryOutcome.MembershipNotFound => ApiProblems.MembershipNotFound(),
            MemberQueryOutcome.OrganizationNotFound => ApiProblems.OrganizationNotFound(),
            MemberQueryOutcome.Forbidden => ApiProblems.Forbidden(),
            _ => throw new ArgumentOutOfRangeException(nameof(accountId), result.Outcome, "Unknown member query outcome."),
        };
    }
}