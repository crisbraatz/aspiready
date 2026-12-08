using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Invitations.Management;
using Aspiready.Core.Features.Invitations.Management.ChangeOrganizationInvitationRecipient;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

using Wolverine;

namespace Aspiready.Api.Features.Invitations.Management.ChangeOrganizationInvitationRecipient;

internal static class ChangeOrganizationInvitationRecipientEndpoint
{
    public static RouteGroupBuilder MapChangeOrganizationInvitationRecipient(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPut("/{organizationId:guid}/invitation", Handle)
            .WithName("ChangeOrganizationInvitationRecipient")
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
    /// Invites another person to administer the organization.
    /// </summary>
    /// <remarks>
    /// Only platform administrators can change the recipient. The previous link stops working and the new one is sent to the new address, valid for 24 hours from sending.
    /// After a cancellation or an expiry this invites the new address. The e-mail is sent once the organization database is ready.
    /// </remarks>
    /// <param name="organizationId">The organization the invitation belongs to.</param>
    /// <param name="request">The new e-mail address and the language.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="localization">The localization settings.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The invitation was replaced and will be sent.</response>
    /// <response code="400">The e-mail address (code <c>invitation.email.format</c>) or the antiforgery token (code <c>antiforgery.invalid</c>) is not valid.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is not a platform administrator (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The organization does not exist (code <c>organization.notFound</c>).</response>
    /// <response code="409">The invitation was accepted or the organization is already active (code <c>invitation.notPending</c>) or the invitation changed while the request ran (code <c>invitation.changed</c>).</response>
    /// <response code="429">Too many requests (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(
        Guid organizationId,
        ChangeOrganizationInvitationRecipientRequest request,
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

        string language = RequestLanguage.Resolve(localization.Value, request.Language);
        ChangeOrganizationInvitationRecipientCommand command = new(session.AccountId, organizationId, request.Email ?? string.Empty, language, httpContext.Connection.RemoteIpAddress?.ToString());
        InvitationManagementResult result = await bus.InvokeAsync<InvitationManagementResult>(command, cancellationToken).ConfigureAwait(false);

        return InvitationManagementProblems.ToResponse(result.Outcome);
    }
}