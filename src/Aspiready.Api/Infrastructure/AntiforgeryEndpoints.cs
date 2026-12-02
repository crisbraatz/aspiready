using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Aspiready.Api.Infrastructure;

internal static class AntiforgeryEndpoints
{
    public static IEndpointRouteBuilder MapAntiforgeryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        _ = endpoints.MapGet("/api/antiforgery/token", IssueToken)
            .WithName("GetAntiforgeryToken")
            .WithTags("Antiforgery");

        return endpoints;
    }

    /// <summary>
    /// Issues the antiforgery token pair for the current visitor.
    /// </summary>
    /// <remarks>
    /// Sets the readable <c>XSRF-TOKEN</c> cookie. The client copies its value into the <c>X-XSRF-TOKEN</c> header of every state-changing request.
    /// Call it again after signing in, because tokens are bound to the signed-in identity.
    /// </remarks>
    /// <param name="antiforgery">The antiforgery service.</param>
    /// <param name="httpContext">The current request.</param>
    /// <response code="204">The token cookie was issued.</response>
    internal static NoContent IssueToken(IAntiforgery antiforgery, HttpContext httpContext)
    {
        AntiforgeryTokens.Issue(antiforgery, httpContext);

        return TypedResults.NoContent();
    }
}