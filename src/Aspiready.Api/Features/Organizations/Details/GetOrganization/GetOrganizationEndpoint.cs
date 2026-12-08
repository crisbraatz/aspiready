using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Organizations.Details.GetOrganization;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Organizations.Details.GetOrganization;

internal static class GetOrganizationEndpoint
{
    public static RouteGroupBuilder MapGetOrganization(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("{organizationId:guid}", Handle)
            .WithName("GetOrganization")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    /// <summary>
    /// Returns an organization for its Settings page.
    /// </summary>
    /// <remarks>
    /// Only administrators of the organization can read it. A person who is not a member gets the same answer as for an unknown identifier. The response is never stored by caches.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The organization, with the version to send in <c>If-Match</c>.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is a member but not an administrator of the organization (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The organization does not exist or the account is not a member (code <c>organization.notFound</c>).</response>
    internal static async Task<Results<Ok<OrganizationResponse>, ProblemHttpResult>> Handle(Guid organizationId, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        GetOrganizationResult result = await bus
            .InvokeAsync<GetOrganizationResult>(new GetOrganizationQuery(session.AccountId, organizationId), cancellationToken)
            .ConfigureAwait(false);

        return result.Outcome switch
        {
            GetOrganizationOutcome.Found => TypedResults.Ok(new OrganizationResponse(organizationId, result.Name, OrganizationStatuses.ToText(result.Status), result.Ready, result.LogoVersion, result.Version)),
            GetOrganizationOutcome.Forbidden => ApiProblems.Forbidden(),
            GetOrganizationOutcome.NotFound => ApiProblems.OrganizationNotFound(),
            _ => throw new ArgumentOutOfRangeException(nameof(organizationId), result.Outcome, "Unknown get outcome."),
        };
    }
}