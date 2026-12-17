using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Organizations.Settings.RenameOrganization;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

using Wolverine;

namespace Aspiready.Api.Features.Organizations.Settings.RenameOrganization;

internal static class RenameOrganizationEndpoint
{
    public static RouteGroupBuilder MapRenameOrganization(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPut("{organizationId:guid}/name", Handle)
            .WithName("RenameOrganization")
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
    /// Renames an organization.
    /// </summary>
    /// <remarks>
    /// Only administrators of the organization can rename it. The request carries the row version read from the organization in the <c>If-Match</c> header; an older or missing version is refused so a stale page never overwrites a newer change.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="request">The new name.</param>
    /// <param name="ifMatch">The <c>version</c> of the organization the page loaded, optionally in quotes.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The organization was renamed.</response>
    /// <response code="400">The name (codes <c>organization.name.required</c>, <c>organization.name.tooLong</c>, <c>organization.name.invalid</c>) or the antiforgery token (code <c>antiforgery.invalid</c>) is not valid.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is a member but not an administrator of the organization (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The organization does not exist, is suspended or the account is not a member (code <c>organization.notFound</c>).</response>
    /// <response code="409">The name is already in use (code <c>organization.name.taken</c>).</response>
    /// <response code="412">The version is missing, stale or the organization changed while the request ran (code <c>organization.versionMismatch</c>).</response>
    /// <response code="429">Too many changes (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>). Nothing changed.</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(
        Guid organizationId,
        RenameOrganizationRequest request,
        [FromHeader(Name = IfMatchHeader.Name)] string? ifMatch,
        IMessageBus bus,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        RenameOrganizationCommand command = new(session.AccountId, organizationId, request.Name ?? string.Empty, IfMatchHeader.ParseVersion(ifMatch), httpContext.Connection.RemoteIpAddress?.ToString());
        RenameOrganizationOutcome outcome = await bus.InvokeAsync<RenameOrganizationOutcome>(command, cancellationToken).ConfigureAwait(false);

        return outcome switch
        {
            RenameOrganizationOutcome.Renamed => TypedResults.NoContent(),
            RenameOrganizationOutcome.NotFound => ApiProblems.OrganizationNotFound(),
            RenameOrganizationOutcome.Forbidden => ApiProblems.Forbidden(),
            RenameOrganizationOutcome.VersionMismatch => ApiProblems.OrganizationVersionMismatch(),
            RenameOrganizationOutcome.NameTaken => ApiProblems.OrganizationNameTaken(),
            _ => throw new ArgumentOutOfRangeException(nameof(request), outcome, "Unknown rename outcome."),
        };
    }
}