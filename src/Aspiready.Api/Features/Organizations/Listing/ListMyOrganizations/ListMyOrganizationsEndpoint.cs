using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Organizations.Listing.ListMyOrganizations;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Organizations.Listing.ListMyOrganizations;

internal static class ListMyOrganizationsEndpoint
{
    public static RouteGroupBuilder MapListMyOrganizations(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet(string.Empty, Handle)
            .WithName("ListMyOrganizations")
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return group;
    }

    /// <summary>
    /// Lists the organizations the signed-in account is an active member of.
    /// </summary>
    /// <remarks>
    /// The oldest organization comes first. The client uses the list to send the person to the configuration of an organization they administer that needs it and to fill the organizations page.
    /// Blocked and removed memberships are not listed.
    /// The response is never stored by caches.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The organizations the account belongs to, each with the role of the account. The list is empty when there are none.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    internal static async Task<Results<Ok<MyOrganizationsResponse>, ProblemHttpResult>> Handle(IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        IReadOnlyList<MyOrganizationSummary> summaries = await bus
            .InvokeAsync<IReadOnlyList<MyOrganizationSummary>>(new ListMyOrganizationsQuery(session.AccountId), cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(new MyOrganizationsResponse([.. summaries.Select(ToResponse)]));
    }

    private static MyOrganizationResponse ToResponse(MyOrganizationSummary summary)
    {
        bool needsConfiguration = summary.Status == OrganizationStatus.NeedsConfiguration;

        return new MyOrganizationResponse(summary.OrganizationId, summary.Name, OrganizationStatuses.ToText(summary.Status), summary.LogoVersion, needsConfiguration, summary.Ready, MembershipRoles.ToText(summary.Role));
    }
}