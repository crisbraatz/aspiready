using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Profile.Photo.RemoveAccountPhoto;
using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Profile.Photo.RemoveAccountPhoto;

internal static class RemoveAccountPhotoEndpoint
{
    public static RouteGroupBuilder MapRemoveAccountPhoto(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapDelete("/photo", Handle)
            .WithName("RemoveAccountPhoto")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Removes the profile photo of the signed-in account.
    /// </summary>
    /// <remarks>
    /// The request carries the profile version in the <c>If-Match</c> header. Removing when there is no photo succeeds without a change. The stored image is deleted afterwards.
    /// </remarks>
    /// <param name="ifMatch">The <c>version</c> of the profile the page loaded, optionally in quotes.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The account has no photo.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="404">The account does not exist (code <c>account.notFound</c>).</response>
    /// <response code="412">The version is missing or stale (code <c>account.versionMismatch</c>).</response>
    /// <response code="429">Too many changes (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>). Nothing changed.</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(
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

        RemoveAccountPhotoCommand command = new(session.AccountId, IfMatchHeader.ParseCounter(ifMatch), httpContext.Connection.RemoteIpAddress?.ToString());
        RemoveAccountPhotoOutcome outcome = await bus.InvokeAsync<RemoveAccountPhotoOutcome>(command, cancellationToken).ConfigureAwait(false);

        return outcome switch
        {
            RemoveAccountPhotoOutcome.Removed => TypedResults.NoContent(),
            RemoveAccountPhotoOutcome.AccountNotFound => ApiProblems.AccountNotFound(),
            RemoveAccountPhotoOutcome.VersionMismatch => ApiProblems.AccountVersionMismatch(),
            _ => throw new ArgumentOutOfRangeException(nameof(ifMatch), outcome, "Unknown remove outcome."),
        };
    }
}