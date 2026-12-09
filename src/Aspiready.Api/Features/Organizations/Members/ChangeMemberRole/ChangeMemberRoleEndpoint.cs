using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Organizations.Members;
using Aspiready.Core.Features.Organizations.Members.ChangeMemberRole;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

using Wolverine;

namespace Aspiready.Api.Features.Organizations.Members.ChangeMemberRole;

internal static class ChangeMemberRoleEndpoint
{
    public static RouteGroupBuilder MapChangeMemberRole(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPut("{organizationId:guid}/members/{accountId:guid}/role", Handle)
            .WithName("ChangeMemberRole")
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
    /// Changes the role of an active or blocked member.
    /// </summary>
    /// <remarks>
    /// Only administrators of an active organization can change roles. The request carries the member <c>version</c> read from the member detail in the <c>If-Match</c> header; a missing or stale version is refused.
    /// An administrator cannot change their own role, and the last active administrator cannot be demoted. The change applies on the member's next request and the member is notified by e-mail.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="accountId">The identifier of the member account.</param>
    /// <param name="request">The new role.</param>
    /// <param name="ifMatch">The <c>version</c> of the member the page loaded, optionally in quotes.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The role was changed. The body holds the updated member.</response>
    /// <response code="400">The role (code <c>invitation.role.invalid</c>) or the antiforgery token (code <c>antiforgery.invalid</c>) is not valid.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is a member but not an administrator of the organization (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The organization does not exist, is not active or the account is not an active member (code <c>organization.notFound</c>), or the member does not exist in the organization (code <c>membership.notFound</c>).</response>
    /// <response code="409">The account is the caller (code <c>membership.self</c>) or the member is the last active administrator (code <c>membership.lastAdministrator</c>).</response>
    /// <response code="412">The version is missing or stale, or the member changed while the request ran (code <c>membership.versionMismatch</c>).</response>
    /// <response code="429">Too many changes (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>). Nothing changed.</response>
    internal static async Task<Results<Ok<MemberDetailResponse>, ProblemHttpResult>> Handle(
        Guid organizationId,
        Guid accountId,
        ChangeMemberRoleRequest request,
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

        MembershipRole? role = MembershipRoles.Parse(request.Role);

        if (role is null)
        {
            return ApiProblems.InvitationRoleInvalid();
        }

        ChangeMemberRoleCommand command = new(session.AccountId, organizationId, accountId, role.Value, IfMatchHeader.ParseVersion(ifMatch), httpContext.Connection.RemoteIpAddress?.ToString());
        MembershipChangeResult result = await bus.InvokeAsync<MembershipChangeResult>(command, cancellationToken).ConfigureAwait(false);

        return result.Outcome == MembershipChangeOutcome.Succeeded
            ? await MemberDetailAfterChange.LoadAsync(bus, session.AccountId, organizationId, accountId, cancellationToken).ConfigureAwait(false)
            : MembershipChangeProblems.ToProblem(result.Outcome);
    }
}