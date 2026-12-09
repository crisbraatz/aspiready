using Aspiready.Api.Features.Organizations;
using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Invitations.MemberInvitations;
using Aspiready.Core.Features.Invitations.MemberInvitations.InviteMember;
using Aspiready.Core.Features.Organizations;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

using Wolverine;

namespace Aspiready.Api.Features.Invitations.MemberInvitations.InviteMember;

internal static class InviteMemberEndpoint
{
    public static RouteGroupBuilder MapInviteMember(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("{organizationId:guid}/invitations", Handle)
            .WithName("InviteMember")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Invites a person to join the organization with a role.
    /// </summary>
    /// <remarks>
    /// Only administrators of an active organization can invite. The invitation is single use, valid for 24 hours from creation, and its e-mail is sent in the language of the request (the configured language in single-language installations).
    /// An address with a pending invitation or an active or blocked membership in the organization is refused. A previously removed person can be invited again. The answer never depends on whether the address has an account elsewhere in the installation.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="request">The e-mail address, the role and the language.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="localization">The localization settings.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="201">The invitation was created and will be sent.</response>
    /// <response code="400">The e-mail address (code <c>invitation.email.format</c>), the role (code <c>invitation.role.invalid</c>) or the antiforgery token (code <c>antiforgery.invalid</c>) is not valid.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is a member but not an administrator of the organization (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The organization does not exist, is not active or the account is not an active member (code <c>organization.notFound</c>).</response>
    /// <response code="409">The address already has a pending invitation (code <c>invitation.alreadyPending</c>) or is already a member (code <c>membership.alreadyMember</c>).</response>
    /// <response code="429">Too many invitations (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>). Nothing changed.</response>
    internal static async Task<Results<Created<InviteMemberResponse>, ProblemHttpResult>> Handle(
        Guid organizationId,
        InviteMemberRequest request,
        IMessageBus bus,
        IOptions<LocalizationOptions> localization,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(localization);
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

        string language = RequestLanguage.Resolve(localization.Value, request.Language);
        InviteMemberCommand command = new(session.AccountId, organizationId, request.Email ?? string.Empty, role.Value, language, httpContext.Connection.RemoteIpAddress?.ToString());
        MemberInvitationResult result = await bus.InvokeAsync<MemberInvitationResult>(command, cancellationToken).ConfigureAwait(false);

        return result.Outcome == MemberInvitationOutcome.Succeeded
            ? TypedResults.Created((string?)null, new InviteMemberResponse(result.InvitationId!.Value))
            : MemberInvitationProblems.ToProblem(result.Outcome);
    }
}