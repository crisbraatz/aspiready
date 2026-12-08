using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Organizations.Logo.RemoveOrganizationLogo;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

using Wolverine;

namespace Aspiready.Api.Features.Organizations.Logo.RemoveOrganizationLogo;

internal static class RemoveOrganizationLogoEndpoint
{
    public static RouteGroupBuilder MapRemoveOrganizationLogo(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapDelete("{organizationId:guid}/logo", Handle)
            .WithName("RemoveOrganizationLogo")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

        return group;
    }

    /// <summary>
    /// Removes the logo of an organization.
    /// </summary>
    /// <remarks>
    /// Only administrators of the organization can remove the logo, and the request carries the organization <c>version</c> in the <c>If-Match</c> header. Removing an organization without a logo succeeds without a change.
    /// The stored image is deleted afterwards.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="ifMatch">The <c>version</c> of the organization the page loaded, optionally in quotes.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The organization has no logo.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is a member but not an administrator of the organization (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The organization does not exist, is suspended or the account is not a member (code <c>organization.notFound</c>).</response>
    /// <response code="412">The version is missing or stale (code <c>organization.versionMismatch</c>).</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(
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

        RemoveOrganizationLogoCommand command = new(session.AccountId, organizationId, IfMatchHeader.ParseVersion(ifMatch), httpContext.Connection.RemoteIpAddress?.ToString());
        RemoveOrganizationLogoOutcome outcome = await bus.InvokeAsync<RemoveOrganizationLogoOutcome>(command, cancellationToken).ConfigureAwait(false);

        return outcome switch
        {
            RemoveOrganizationLogoOutcome.Removed => TypedResults.NoContent(),
            RemoveOrganizationLogoOutcome.NotFound => ApiProblems.OrganizationNotFound(),
            RemoveOrganizationLogoOutcome.Forbidden => ApiProblems.Forbidden(),
            RemoveOrganizationLogoOutcome.VersionMismatch => ApiProblems.OrganizationVersionMismatch(),
            _ => throw new ArgumentOutOfRangeException(nameof(organizationId), outcome, "Unknown remove outcome."),
        };
    }
}