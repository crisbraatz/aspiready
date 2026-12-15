using Aspiready.Api.Features.Organizations;
using Aspiready.Api.Features.Platform.Organizations;
using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Common.Paging;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Platform.Accounts;
using Aspiready.Core.Features.Platform.Accounts.ListPlatformAccountOrganizations;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Platform.Accounts.ListPlatformAccountOrganizations;

internal static class ListPlatformAccountOrganizationsEndpoint
{
    public static RouteGroupBuilder MapListPlatformAccountOrganizations(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("{accountId:guid}/organizations", Handle)
            .WithName("ListPlatformAccountOrganizations")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    /// <summary>
    /// Lists the organizations an account belongs to.
    /// </summary>
    /// <remarks>
    /// Only platform administrators can read it. Active and blocked memberships are listed, 20 per page ordered by organization name (organizations without a name last), whatever the status of the organization. Removed memberships are not listed. A page beyond the last returns the last page.
    /// The response is never stored by caches.
    /// </remarks>
    /// <param name="accountId">The identifier of the account.</param>
    /// <param name="page">The page number, starting at 1. Smaller values count as 1.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The requested page.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is not an active platform administrator (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The account does not exist or was deleted (code <c>account.notFound</c>).</response>
    internal static async Task<Results<Ok<PlatformAccountOrganizationsResponse>, ProblemHttpResult>> Handle(Guid accountId, int? page, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        ListPlatformAccountOrganizationsQuery query = new(session.AccountId, accountId, page ?? 1);
        ListPlatformAccountOrganizationsResult result = await bus.InvokeAsync<ListPlatformAccountOrganizationsResult>(query, cancellationToken).ConfigureAwait(false);

        return result.Outcome == PlatformAccountQueryOutcome.Found
            ? TypedResults.Ok(ToResponse(result))
            : PlatformAccountQueryProblems.ToProblem(result.Outcome);
    }

    private static PlatformAccountOrganizationsResponse ToResponse(ListPlatformAccountOrganizationsResult result)
    {
        PlatformAccountOrganizationResponse[] items =
        [
            .. result.Items.Select(item => new PlatformAccountOrganizationResponse(
                item.OrganizationId,
                item.Name,
                item.LogoVersion,
                MembershipRoles.ToText(item.Role),
                MembershipStatuses.ToText(item.MembershipStatus),
                PlatformOrganizationStatusTexts.ToText(item.OrganizationStatus))),
        ];

        return new PlatformAccountOrganizationsResponse(items, result.Page, ListPaging.PageSize, result.Total);
    }
}