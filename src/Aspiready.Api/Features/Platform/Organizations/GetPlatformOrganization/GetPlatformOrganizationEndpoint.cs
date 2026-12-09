using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Platform.Organizations;
using Aspiready.Core.Features.Platform.Organizations.GetPlatformOrganization;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Platform.Organizations.GetPlatformOrganization;

internal static class GetPlatformOrganizationEndpoint
{
    public static RouteGroupBuilder MapGetPlatformOrganization(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("{organizationId:guid}", Handle)
            .WithName("GetPlatformOrganization")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    /// <summary>
    /// Gets an organization.
    /// </summary>
    /// <remarks>
    /// Only platform administrators can read it. Any organization is returned, suspended ones included, and the caller does not need to be a member.
    /// The response is never stored by caches.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The organization.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is not an active platform administrator (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The organization does not exist (code <c>organization.notFound</c>).</response>
    internal static async Task<Results<Ok<PlatformOrganizationDetailResponse>, ProblemHttpResult>> Handle(Guid organizationId, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        GetPlatformOrganizationResult result = await bus.InvokeAsync<GetPlatformOrganizationResult>(new GetPlatformOrganizationQuery(session.AccountId, organizationId), cancellationToken).ConfigureAwait(false);

        return result is { Outcome: PlatformOrganizationQueryOutcome.Found, Detail: { } detail }
            ? TypedResults.Ok(PlatformOrganizationDetailResponses.ToResponse(detail))
            : PlatformOrganizationQueryProblems.ToProblem(result.Outcome);
    }
}