using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Platform.Organizations.ListPlatformOrganizations;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Platform.Organizations.ListPlatformOrganizations;

internal static class ListPlatformOrganizationsEndpoint
{
    public static RouteGroupBuilder MapListPlatformOrganizations(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet(string.Empty, Handle)
            .WithName("ListPlatformOrganizations")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return group;
    }

    /// <summary>
    /// Lists the organizations of the installation, newest first.
    /// </summary>
    /// <remarks>
    /// Only platform administrators can list organizations. The status is derived: an organization is preparing until its database is ready, then it needs configuration until it is configured. A suspended organization is reported as suspended whatever its database state.
    /// The responsible e-mail address is returned only while an invitation is pending. The response is never stored by caches.
    /// </remarks>
    /// <param name="page">The page number, starting at 1. Smaller values count as 1.</param>
    /// <param name="pageSize">The number of organizations per page. It defaults to 50 and is limited to 1 through 100.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The requested page.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is not a platform administrator (code <c>authorization.forbidden</c>).</response>
    internal static async Task<Results<Ok<PlatformOrganizationsResponse>, ProblemHttpResult>> Handle(
        int? page,
        int? pageSize,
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

        ListPlatformOrganizationsQuery query = new(session.AccountId, page ?? 1, pageSize ?? ListPlatformOrganizationsHandler.DefaultPageSize);
        ListPlatformOrganizationsResult result = await bus.InvokeAsync<ListPlatformOrganizationsResult>(query, cancellationToken).ConfigureAwait(false);

        if (result.Outcome == ListPlatformOrganizationsOutcome.NotPlatformAdministrator)
        {
            return ApiProblems.Forbidden();
        }

        PlatformOrganizationResponse[] items = [.. result.Items.Select(ToResponse)];

        return TypedResults.Ok(new PlatformOrganizationsResponse(items, result.Page, result.PageSize, result.Total, result.AllowMultiple));
    }

    private static PlatformOrganizationResponse ToResponse(PlatformOrganizationSummary summary)
    {
        string status = summary.Status switch
        {
            PlatformOrganizationStatus.Preparing => "preparing",
            PlatformOrganizationStatus.NeedsConfiguration => "needsConfiguration",
            PlatformOrganizationStatus.Active => "active",
            PlatformOrganizationStatus.Suspended => "suspended",
            _ => throw new ArgumentOutOfRangeException(nameof(summary), summary.Status, "Unknown organization status."),
        };

        return new PlatformOrganizationResponse(
            summary.OrganizationId,
            summary.Name,
            status,
            summary.ResponsibleEmail,
            summary.InvitationManageable,
            summary.DatabaseName,
            summary.LogoVersion,
            summary.CreatedAt);
    }
}