using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Common.Images;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Organizations.Logo.UploadOrganizationLogo;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

using Wolverine;

namespace Aspiready.Api.Features.Organizations.Logo.UploadOrganizationLogo;

internal static class UploadOrganizationLogoEndpoint
{
    public static RouteGroupBuilder MapUploadOrganizationLogo(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPut("{organizationId:guid}/logo", Handle)
            .WithName("UploadOrganizationLogo")
            .Accepts<byte[]>(ImageFormat.Png, ImageFormat.Jpeg, ImageFormat.WebP)
            .WithMetadata(new RequestSizeLimitAttribute(ImageFormat.MaxBytes))
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Stores the logo of an organization.
    /// </summary>
    /// <remarks>
    /// The body is the raw image: PNG, JPEG or WebP of at most 1 MB (1,048,576 bytes). The real format comes from the leading bytes of the file, whatever <c>Content-Type</c> says.
    /// Only administrators of the organization can upload, and the request carries the organization <c>version</c> in the <c>If-Match</c> header: a missing or malformed value is refused before the body is read, and a stale one before the logo is stored.
    /// The previous logo is removed from the storage afterwards. The new logo version changes the image address, so caches never show an old logo.
    /// </remarks>
    /// <param name="organizationId">The identifier of the organization.</param>
    /// <param name="ifMatch">The <c>version</c> of the organization the page loaded, optionally in quotes.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request, whose body is the image.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The logo is stored. The body holds its version.</response>
    /// <response code="400">The image is larger than 1 MB (code <c>organization.logo.tooLarge</c>), is not a PNG, JPEG or WebP image (code <c>organization.logo.unsupported</c>) or the antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="403">The account is a member but not an administrator of the organization (code <c>authorization.forbidden</c>).</response>
    /// <response code="404">The organization does not exist, is suspended or the account is not a member (code <c>organization.notFound</c>).</response>
    /// <response code="412">The version is missing or stale (code <c>organization.versionMismatch</c>).</response>
    /// <response code="429">Too many uploads (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The file storage is unavailable (code <c>storage.unavailable</c>) or the request limiter is unavailable (code <c>rateLimit.unavailable</c>). Nothing changed.</response>
    internal static async Task<Results<Ok<UploadOrganizationLogoResponse>, ProblemHttpResult>> Handle(
        Guid organizationId,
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

        uint? expectedVersion = IfMatchHeader.ParseVersion(ifMatch);

        if (expectedVersion is null)
        {
            return ApiProblems.OrganizationVersionMismatch();
        }

        byte[] content = await ImageContent.ReadBoundedAsync(httpContext.Request.Body, cancellationToken).ConfigureAwait(false);
        UploadOrganizationLogoCommand command = new(session.AccountId, organizationId, expectedVersion, content, httpContext.Connection.RemoteIpAddress?.ToString());
        UploadOrganizationLogoResult result = await bus.InvokeAsync<UploadOrganizationLogoResult>(command, cancellationToken).ConfigureAwait(false);

        return result.Outcome switch
        {
            UploadOrganizationLogoOutcome.Uploaded => TypedResults.Ok(new UploadOrganizationLogoResponse(result.LogoVersion!.Value)),
            UploadOrganizationLogoOutcome.NotFound => ApiProblems.OrganizationNotFound(),
            UploadOrganizationLogoOutcome.Forbidden => ApiProblems.Forbidden(),
            UploadOrganizationLogoOutcome.VersionMismatch => ApiProblems.OrganizationVersionMismatch(),
            UploadOrganizationLogoOutcome.TooLarge => ApiProblems.OrganizationLogoTooLarge(),
            UploadOrganizationLogoOutcome.Unsupported => ApiProblems.OrganizationLogoUnsupported(),
            UploadOrganizationLogoOutcome.StorageUnavailable => ApiProblems.StorageUnavailable(),
            _ => throw new ArgumentOutOfRangeException(nameof(organizationId), result.Outcome, "Unknown upload outcome."),
        };
    }
}