using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Organizations.Configuration.ConfigureOrganization;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Organizations.Configuration.ConfigureOrganization;

internal static class ConfigureOrganizationEndpoint
{
    public static RouteGroupBuilder MapConfigureOrganization(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPost("{organizationId:guid}/configuration", Handle)
            .WithName("ConfigureOrganization")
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
    /// Completes the configuration of an organization.
    /// </summary>
    /// <remarks>
    /// Only administrators of the organization can configure it. In one transaction the name is stored, the organization becomes active and the audit entry is written.
    /// An organization whose database is still being prepared cannot be configured yet.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="request">The organization name.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The organization is configured and active.</response>
    /// <response code="400">The name (codes <c>organization.name.required</c>, <c>organization.name.tooLong</c>, <c>organization.name.invalid</c>) or the antiforgery token (code <c>antiforgery.invalid</c>) is not valid.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is a member but not an administrator of the organization (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The organization does not exist, is suspended or the account is not a member (code <c>organization.notFound</c>).</response>
    /// <response code="409">The name is already in use (code <c>organization.name.taken</c>), the organization is still preparing (code <c>organization.preparing</c>) or it is already configured, also when another request configured it first (code <c>organization.alreadyConfigured</c>).</response>
    /// <response code="429">Too many changes (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>). Nothing changed.</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(
        Guid organizationId,
        ConfigureOrganizationRequest request,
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

        ConfigureOrganizationCommand command = new(session.AccountId, organizationId, request.Name ?? string.Empty, httpContext.Connection.RemoteIpAddress?.ToString());
        ConfigureOrganizationOutcome outcome = await bus.InvokeAsync<ConfigureOrganizationOutcome>(command, cancellationToken).ConfigureAwait(false);

        return outcome switch
        {
            ConfigureOrganizationOutcome.Configured => TypedResults.NoContent(),
            ConfigureOrganizationOutcome.NotFound => ApiProblems.OrganizationNotFound(),
            ConfigureOrganizationOutcome.Forbidden => ApiProblems.Forbidden(),
            ConfigureOrganizationOutcome.Preparing => ApiProblems.OrganizationPreparing(),
            ConfigureOrganizationOutcome.AlreadyConfigured => ApiProblems.OrganizationAlreadyConfigured(),
            ConfigureOrganizationOutcome.NameTaken => ApiProblems.OrganizationNameTaken(),
            _ => throw new ArgumentOutOfRangeException(nameof(request), outcome, "Unknown configure outcome."),
        };
    }
}