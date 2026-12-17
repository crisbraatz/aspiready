using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Platform.Organizations.CreateOrganization;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

using Wolverine;

namespace Aspiready.Api.Features.Platform.Organizations.CreateOrganization;

internal static class CreateOrganizationEndpoint
{
    public static RouteGroupBuilder MapCreateOrganization(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost(string.Empty, Handle)
            .WithName("CreateOrganization")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Creates an organization and invites the person who will configure it.
    /// </summary>
    /// <remarks>
    /// Only platform administrators can create organizations. In one transaction the organization, its database location, the organization invitation and the audit entries are stored, and the database provisioning is queued.
    /// The invitation e-mail is sent after the database is ready, in the language of the request (the configured language in single-language installations).
    /// Creating organizations is refused while the installation allows a single organization.
    /// </remarks>
    /// <param name="request">The name, the responsible e-mail address and the language.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="localization">The localization settings.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="201">The organization was created and is preparing its database.</response>
    /// <response code="400">The name (codes <c>organization.name.required</c>, <c>organization.name.tooLong</c>, <c>organization.name.invalid</c>), the e-mail address (code <c>invitation.email.format</c>) or the antiforgery token (code <c>antiforgery.invalid</c>) is not valid.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is not a platform administrator (code <c>authorization.forbidden</c>).</response>
    /// <response code="409">The name is already in use (code <c>organization.name.taken</c>) or the installation allows a single organization (code <c>organization.multipleNotAllowed</c>).</response>
    /// <response code="429">Too many requests (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>).</response>
    internal static async Task<Results<Created<CreateOrganizationResponse>, ProblemHttpResult>> Handle(
        CreateOrganizationRequest request,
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
        CreateOrganizationCommand command = new(session.AccountId, request.Name ?? string.Empty, request.ResponsibleEmail ?? string.Empty, language, httpContext.Connection.RemoteIpAddress?.ToString());
        CreateOrganizationResult result = await bus.InvokeAsync<CreateOrganizationResult>(command, cancellationToken).ConfigureAwait(false);

        return result.Outcome switch
        {
            CreateOrganizationOutcome.Created => TypedResults.Created((string?)null, new CreateOrganizationResponse(result.OrganizationId!.Value)),
            CreateOrganizationOutcome.NotPlatformAdministrator => ApiProblems.Forbidden(),
            CreateOrganizationOutcome.MultipleNotAllowed => ApiProblems.OrganizationMultipleNotAllowed(),
            CreateOrganizationOutcome.NameTaken => ApiProblems.OrganizationNameTaken(),
            _ => throw new ArgumentOutOfRangeException(nameof(request), result.Outcome, "Unknown create outcome."),
        };
    }
}