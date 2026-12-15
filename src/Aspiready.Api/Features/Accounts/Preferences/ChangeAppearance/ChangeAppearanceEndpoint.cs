using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Preferences.ChangeAppearance;
using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Preferences.ChangeAppearance;

internal static class ChangeAppearanceEndpoint
{
    public static RouteGroupBuilder MapChangeAppearance(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPut("/appearance", Handle)
            .WithName("ChangeAppearance")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Changes the appearance of the pages for the signed-in account.
    /// </summary>
    /// <remarks>
    /// The last change wins, so the request carries no <c>If-Match</c> header.
    /// </remarks>
    /// <param name="request">The new appearance.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The appearance was changed.</response>
    /// <response code="400">The appearance is not supported (code <c>account.appearance.unsupported</c>) or the antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="404">The account does not exist (code <c>account.notFound</c>).</response>
    /// <response code="429">Too many changes (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>). Nothing changed.</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(
        ChangeAppearanceRequest request,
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

        ChangeAppearanceCommand command = new(session.AccountId, request.Appearance ?? string.Empty, httpContext.Connection.RemoteIpAddress?.ToString());
        ChangeAppearanceOutcome outcome = await bus.InvokeAsync<ChangeAppearanceOutcome>(command, cancellationToken).ConfigureAwait(false);

        return outcome switch
        {
            ChangeAppearanceOutcome.Changed => TypedResults.NoContent(),
            ChangeAppearanceOutcome.AccountNotFound => ApiProblems.AccountNotFound(),
            _ => throw new ArgumentOutOfRangeException(nameof(request), outcome, "Unknown change appearance outcome."),
        };
    }
}