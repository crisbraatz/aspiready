using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Profile.Photo.GetAccountPhoto;
using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Profile.Photo.GetAccountPhoto;

internal static class GetAccountPhotoEndpoint
{
    public static RouteGroupBuilder MapGetAccountPhoto(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapGet("{accountId:guid}/photo", Handle)
            .WithName("GetAccountPhoto")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Returns the profile photo of an account.
    /// </summary>
    /// <remarks>
    /// Only the account itself, accounts that share an active organization with it and platform administrators can read the photo. Administrators of an organization can also read the photo of its blocked members. Everyone else gets the same answer as for an account without a photo.
    /// The image is served with its verified type, <c>X-Content-Type-Options: nosniff</c>, an inline disposition, a sandboxing content security policy and a one-year immutable private cache. The <c>v</c> value changes with every photo, so a new photo has a new address.
    /// </remarks>
    /// <param name="accountId">The identifier of the account that owns the photo.</param>
    /// <param name="v">The photo version from the profile, member or account response. A version that is not the current one is not found.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The image bytes.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="404">The account has no such photo or the signed-in account may not see it (code <c>account.notFound</c>).</response>
    /// <response code="503">The file storage is unavailable (code <c>storage.unavailable</c>).</response>
    internal static async Task<Results<FileStreamHttpResult, ProblemHttpResult>> Handle(Guid accountId, Guid? v, IMessageBus bus, HttpContext httpContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        GetAccountPhotoResult result = await bus
            .InvokeAsync<GetAccountPhotoResult>(new GetAccountPhotoQuery(session.AccountId, accountId, v), cancellationToken)
            .ConfigureAwait(false);

        if (result.Outcome == GetAccountPhotoOutcome.StorageUnavailable)
        {
            return ApiProblems.StorageUnavailable();
        }

        if (result.Outcome != GetAccountPhotoOutcome.Found || result.Image is null)
        {
            return ApiProblems.AccountNotFound();
        }

        httpContext.Response.RegisterForDispose(result.Image);
        httpContext.Response.Headers.XContentTypeOptions = "nosniff";
        httpContext.Response.Headers.ContentDisposition = "inline";
        httpContext.Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
        httpContext.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        httpContext.Response.ContentLength = result.Image.Length;

        return TypedResults.Stream(result.Image.Content, result.ContentType);
    }
}