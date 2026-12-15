using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Common.Images;
using Aspiready.Core.Features.Accounts.Profile.Photo.UploadAccountPhoto;
using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Profile.Photo.UploadAccountPhoto;

internal static class UploadAccountPhotoEndpoint
{
    public static RouteGroupBuilder MapUploadAccountPhoto(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPut("/photo", Handle)
            .WithName("UploadAccountPhoto")
            .Accepts<byte[]>(ImageFormat.Png, ImageFormat.Jpeg, ImageFormat.WebP)
            .WithMetadata(new RequestSizeLimitAttribute(ImageFormat.MaxBytes))
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Stores the profile photo of the signed-in account.
    /// </summary>
    /// <remarks>
    /// The body is the raw image: PNG, JPEG or WebP of at most 1 MB (1,048,576 bytes). The real format comes from the leading bytes of the file, whatever <c>Content-Type</c> says.
    /// The request carries the profile version in the <c>If-Match</c> header: a missing or malformed value is refused before the body is read, a stale one before the photo is stored, and a change increments it. The previous photo is removed from the storage afterwards. The new photo version changes the image address, so caches never show an old photo.
    /// </remarks>
    /// <param name="ifMatch">The <c>version</c> of the profile the page loaded, optionally in quotes.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request, whose body is the image.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The photo is stored. The body holds its version.</response>
    /// <response code="400">The image is larger than 1 MB (code <c>account.photo.tooLarge</c>), is not a PNG, JPEG or WebP image (code <c>account.photo.unsupported</c>) or the antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="404">The account does not exist (code <c>account.notFound</c>).</response>
    /// <response code="412">The version is missing or stale (code <c>account.versionMismatch</c>).</response>
    /// <response code="429">Too many uploads (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The file storage is unavailable (code <c>storage.unavailable</c>) or the request limiter is unavailable (code <c>rateLimit.unavailable</c>). Nothing changed.</response>
    internal static async Task<Results<Ok<UploadAccountPhotoResponse>, ProblemHttpResult>> Handle(
        [FromHeader(Name = IfMatchHeader.Name)] string? ifMatch,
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

        int? expectedVersion = IfMatchHeader.ParseCounter(ifMatch);

        if (expectedVersion is null)
        {
            return ApiProblems.AccountVersionMismatch();
        }

        byte[] content = await ImageContent.ReadBoundedAsync(httpContext.Request.Body, cancellationToken).ConfigureAwait(false);
        UploadAccountPhotoCommand command = new(session.AccountId, expectedVersion, content, httpContext.Connection.RemoteIpAddress?.ToString());
        UploadAccountPhotoResult result = await bus.InvokeAsync<UploadAccountPhotoResult>(command, cancellationToken).ConfigureAwait(false);

        return result.Outcome switch
        {
            UploadAccountPhotoOutcome.Uploaded => TypedResults.Ok(new UploadAccountPhotoResponse(result.PhotoVersion!.Value)),
            UploadAccountPhotoOutcome.AccountNotFound => ApiProblems.AccountNotFound(),
            UploadAccountPhotoOutcome.VersionMismatch => ApiProblems.AccountVersionMismatch(),
            UploadAccountPhotoOutcome.TooLarge => ApiProblems.AccountPhotoTooLarge(),
            UploadAccountPhotoOutcome.Unsupported => ApiProblems.AccountPhotoUnsupported(),
            UploadAccountPhotoOutcome.StorageUnavailable => ApiProblems.StorageUnavailable(),
            _ => throw new ArgumentOutOfRangeException(nameof(ifMatch), result.Outcome, "Unknown upload outcome."),
        };
    }
}