using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Accounts.Preferences.ChangeLanguage;
using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

using Wolverine;

namespace Aspiready.Api.Features.Accounts.Preferences.ChangeLanguage;

internal static class ChangeLanguageEndpoint
{
    public static RouteGroupBuilder MapChangeLanguage(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        _ = group.MapPut("/language", Handle)
            .WithName("ChangeLanguage")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return group;
    }

    /// <summary>
    /// Changes the language of pages and e-mails for the signed-in account.
    /// </summary>
    /// <remarks>
    /// The last change wins, so the request carries no <c>If-Match</c> header. In single-language installations only the configured language is accepted.
    /// </remarks>
    /// <param name="request">The new language.</param>
    /// <param name="localization">The localization settings of the installation.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="httpContext">The current request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The language was changed.</response>
    /// <response code="400">The language is not supported (code <c>account.language.unsupported</c>) or the antiforgery token is missing (code <c>antiforgery.invalid</c>).</response>
    /// <response code="401">There is no signed-in account (code <c>authentication.required</c>).</response>
    /// <response code="404">The account does not exist (code <c>account.notFound</c>).</response>
    /// <response code="429">Too many changes (code <c>rateLimit.exceeded</c>). The <c>Retry-After</c> header holds the seconds to wait.</response>
    /// <response code="503">The request limiter is unavailable (code <c>rateLimit.unavailable</c>). Nothing changed.</response>
    internal static async Task<Results<NoContent, ProblemHttpResult>> Handle(
        ChangeLanguageRequest request,
        IOptions<LocalizationOptions> localization,
        IMessageBus bus,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(httpContext);

        AuthenticatedSession? session = SessionClaims.Read(httpContext.User);

        if (session is null)
        {
            return ApiProblems.AuthenticationRequired();
        }

        LocalizationOptions settings = localization.Value;
        IReadOnlyList<string> allowed = string.Equals(settings.Mode, LocalizationMode.SingleLanguage, StringComparison.Ordinal) ? [settings.Language] : SupportedLanguage.All;
        ChangeLanguageCommand command = new(session.AccountId, request.Language ?? string.Empty, allowed, httpContext.Connection.RemoteIpAddress?.ToString());
        ChangeLanguageOutcome outcome = await bus.InvokeAsync<ChangeLanguageOutcome>(command, cancellationToken).ConfigureAwait(false);

        return outcome switch
        {
            ChangeLanguageOutcome.Changed => TypedResults.NoContent(),
            ChangeLanguageOutcome.AccountNotFound => ApiProblems.AccountNotFound(),
            _ => throw new ArgumentOutOfRangeException(nameof(request), outcome, "Unknown change language outcome."),
        };
    }
}