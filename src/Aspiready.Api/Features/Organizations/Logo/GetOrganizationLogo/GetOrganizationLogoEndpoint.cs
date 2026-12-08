using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Organizations.Logo.GetOrganizationLogo;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Organizations.Logo.GetOrganizationLogo;

internal static class GetOrganizationLogoEndpoint
{
    public static RouteGroupBuilder MapGetOrganizationLogo(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("{organizationId:guid}/logo", Handle)
            .WithName("GetOrganizationLogo")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Returns the logo image of an organization.
    /// </summary>
    /// <remarks>
    /// Organization members and platform administrators can read the logo; everyone else gets the same answer as for an unknown organization.
    /// The image is served with its verified type, <c>X-Content-Type-Options: nosniff</c>, an inline disposition, a sandboxing content security policy and a one-year immutable private cache. The <c>v</c> value changes with every logo, so a new logo has a new address.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="v">The logo version from the organization. A version that is not the current one is not found.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The image bytes.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="404">The organization has no such logo or the account may not see it (code <c>organization.notFound</c>).</response>
    /// <response code="503">The file storage is unavailable (code <c>storage.unavailable</c>).</response>
    internal static async Task<Results<FileStreamHttpResult, ProblemHttpResult>> Handle(Guid organizationId, Guid? v, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        GetOrganizationLogoResult result = await bus
            .InvokeAsync<GetOrganizationLogoResult>(new GetOrganizationLogoQuery(session.AccountId, organizationId, v), cancellationToken)
            .ConfigureAwait(false);

        if (result.Outcome == GetOrganizationLogoOutcome.StorageUnavailable)
        {
            return ApiProblems.StorageUnavailable();
        }

        if (result.Outcome != GetOrganizationLogoOutcome.Found || result.Image is null)
        {
            return ApiProblems.OrganizationNotFound();
        }

        httpContext.Response.RegisterForDispose(result.Image);
        httpContext.Response.Headers.XContentTypeOptions = "nosniff";
        httpContext.Response.Headers.ContentDisposition = "inline";
        httpContext.Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        httpContext.Response.Headers.CacheControl = "private, max-age=31536000, immutable";

        return TypedResults.Stream(result.Image.Content, result.ContentType);
    }
}