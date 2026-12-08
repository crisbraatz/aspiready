using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Invitations.Management;
using Aspiready.Core.Features.Invitations.Management.ResendOrganizationInvitation;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Invitations.Management.ResendOrganizationInvitation;

internal static class ResendOrganizationInvitationEndpoint
{
    public static RouteGroupBuilder MapResendOrganizationInvitation(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("/{organizationId:guid}/invitation/resend", Handle)
            .WithName("ResendOrganizationInvitation")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Sends the organization invitation again with a new link.
    /// </summary>
    /// <remarks>
    /// Only platform administrators can resend invitations. The previous link stops working and the new one is valid for 24 hours from sending.
    /// After a cancellation or an expiry this invites the same address again. The e-mail is sent once the organization database is ready.
    /// </remarks>
    /// <param name="organizationId">The organization the invitation belongs to.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The invitation was replaced and will be sent.</response>
    /// <response code="400">The antiforgery token is missing or invalid (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is not a platform administrator (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The organization does not exist (code <c>organization.notFound</c>).</response>
    /// <response code="409">The invitation was accepted or the organization is already active (code <c>invitation.notPending</c>) or the invitation changed while the request ran (code <c>invitation.changed</c>).</response>
    /// <response code="429">Too many requests (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(Guid organizationId, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        ResendOrganizationInvitationCommand command = new(session.AccountId, organizationId, httpContext.Connection.RemoteIpAddress?.ToString());
        InvitationManagementResult result = await bus.InvokeAsync<InvitationManagementResult>(command, cancellationToken).ConfigureAwait(false);

        return InvitationManagementProblems.ToResponse(result.Outcome);
    }
}