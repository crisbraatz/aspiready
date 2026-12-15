using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Profile.ChangeName;
using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Profile.ChangeName;

internal static class ChangeNameEndpoint
{
    public static RouteGroupBuilder MapChangeName(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPut("/name", Handle)
            .WithName("ChangeName")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Changes the name of the signed-in account.
    /// </summary>
    /// <remarks>
    /// The request carries the profile version read from the profile in the <c>If-Match</c> header; an older or missing version is refused so a stale page never overwrites a newer change. A change increments the version.
    /// </remarks>
    /// <param name="request">The new name.</param>
    /// <param name="ifMatch">The <c>version</c> of the profile the page loaded, optionally in quotes.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The name was changed.</response>
    /// <response code="400">The name (codes <c>account.name.required</c>, <c>account.name.tooLong</c>) or the antiforgery token (code <c>antiforgery.invalid</c>) is not valid.</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="404">The account does not exist (code <c>account.notFound</c>).</response>
    /// <response code="412">The version is missing or stale (code <c>account.versionMismatch</c>).</response>
    /// <response code="429">Too many changes (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>). Nothing changed.</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(
        ChangeNameRequest request,
        [FromHeader(Name = IfMatchHeader.Name)] string? ifMatch,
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

        ChangeNameCommand command = new(session.AccountId, request.Name ?? string.Empty, IfMatchHeader.ParseCounter(ifMatch), httpContext.Connection.RemoteIpAddress?.ToString());
        ChangeNameOutcome outcome = await bus.InvokeAsync<ChangeNameOutcome>(command, cancellationToken).ConfigureAwait(false);

        return outcome switch
        {
            ChangeNameOutcome.Changed => TypedResults.NoContent(),
            ChangeNameOutcome.AccountNotFound => ApiProblems.AccountNotFound(),
            ChangeNameOutcome.VersionMismatch => ApiProblems.AccountVersionMismatch(),
            _ => throw new ArgumentOutOfRangeException(nameof(request), outcome, "Unknown change name outcome."),
        };
    }
}