using Aspiready.Api.Features.Platform.Organizations.GetPlatformOrganization;
using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Platform.Organizations;
using Aspiready.Core.Features.Platform.Organizations.ReactivateOrganization;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

using Wolverine;

namespace Aspiready.Api.Features.Platform.Organizations.ReactivateOrganization;

internal static class ReactivateOrganizationEndpoint
{
    public static RouteGroupBuilder MapReactivateOrganization(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapDelete("{organizationId:guid}/suspension", Handle)
            .WithName("ReactivateOrganization")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Reactivates a suspended organization.
    /// </summary>
    /// <remarks>
    /// Only platform administrators can reactivate. The request carries the organization <c>version</c> in the <c>If-Match</c> header. Access comes back with the same roles, and invitations that did not expire work again. Every active administrator of an active account is notified by e-mail.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="ifMatch">The <c>version</c> of the organization the page loaded, optionally in quotes.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The organization was reactivated. The body holds the updated organization.</response>
    /// <response code="400">The antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is not an active platform administrator (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The organization does not exist (code <c>organization.notFound</c>).</response>
    /// <response code="409">The organization is not suspended (code <c>organization.notSuspended</c>).</response>
    /// <response code="412">The version is missing or stale (code <c>organization.versionMismatch</c>).</response>
    /// <response code="429">Too many changes (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>). Nothing changed.</response>
    internal static async Task<Results<Ok<PlatformOrganizationDetailResponse>, ProblemHttpResult>> Handle(
        Guid organizationId,
        [FromHeader(Name = IfMatchHeader.Name)] string? ifMatch,
        IMessageBus bus,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        ReactivateOrganizationCommand command = new(session.AccountId, organizationId, IfMatchHeader.ParseVersion(ifMatch), httpContext.Connection.RemoteIpAddress?.ToString());
        OrganizationStatusChangeResult result = await bus.InvokeAsync<OrganizationStatusChangeResult>(command, cancellationToken).ConfigureAwait(false);

        return result.Outcome == OrganizationStatusChangeOutcome.Succeeded
            ? await PlatformOrganizationAfterChange.LoadAsync(bus, session.AccountId, organizationId, cancellationToken).ConfigureAwait(false)
            : OrganizationStatusChangeProblems.ToProblem(result.Outcome);
    }
}