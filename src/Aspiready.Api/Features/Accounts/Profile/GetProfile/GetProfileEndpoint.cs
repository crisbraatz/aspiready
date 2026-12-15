using System.Globalization;

using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Profile.GetProfile;
using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Profile.GetProfile;

internal static class GetProfileEndpoint
{
    public static RouteGroupBuilder MapGetProfile(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("/profile", Handle)
            .WithName("GetProfile")
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return group;
    }

    /// <summary>
    /// Returns the profile of the signed-in account.
    /// </summary>
    /// <remarks>
    /// The profile belongs to the signed-in account itself. The <c>ETag</c> header and the <c>version</c> field hold the profile version to send in the <c>If-Match</c> header of the changes. The response is never stored by caches.
    /// </remarks>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The profile of the account.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    internal static async Task<Results<Ok<ProfileResponse>, ProblemHttpResult>> Handle(IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        GetProfileResult result = await bus.InvokeAsync<GetProfileResult>(new GetProfileQuery(session.AccountId), cancellationToken).ConfigureAwait(false);

        if (result is not { Outcome: GetProfileOutcome.Found, Profile: { } profile })
        {
            return ApiProblems.AuthenticationRequired();
        }

        httpContext.Response.Headers[HeaderNames.ETag] = $"\"{profile.Version.ToString(CultureInfo.InvariantCulture)}\"";

        return TypedResults.Ok(new ProfileResponse(profile.AccountId, profile.Name, profile.Email, profile.PhotoVersion, profile.Language, profile.Appearance.ToString(), profile.Version));
    }
}