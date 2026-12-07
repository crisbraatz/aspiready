using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Platform.Support;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace Aspiready.Api.Features.Platform.Support.GetSupportContacts;

internal static class GetSupportContactsEndpoint
{
    public static IEndpointRouteBuilder MapGetSupportContacts(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        _ = endpoints.MapGet("/api/support", Handle)
            .WithName("GetSupportContacts")
            .WithTags("Support");

        return endpoints;
    }

    /// <summary>
    /// Gets how to contact the people who run this installation.
    /// </summary>
    /// <remarks>
    /// The e-mail address, the web address and the message come from the installation configuration and each one is <c>null</c> when it is not configured.
    /// The message is the one written for the requested language; in <c>single</c> mode the configured language is used whatever the request says, and an unsupported language falls back to the default language.
    /// </remarks>
    /// <param name="language">The page language: <c>en</c>, <c>pt-BR</c> or <c>es</c>.</param>
    /// <param name="support">The support settings of the installation.</param>
    /// <param name="localization">The localization settings of the installation.</param>
    /// <response code="200">The support contacts.</response>
    internal static Ok<SupportContactsResponse> Handle(string? language, IOptions<SupportOptions> support, IOptions<LocalizationOptions> localization)
    {
        ArgumentNullException.ThrowIfNull(support);
        ArgumentNullException.ThrowIfNull(localization);

        SupportOptions options = support.Value;
        string pageLanguage = ResolveLanguage(language, localization.Value);
        bool hasMessage = options.Message.TryGetValue(pageLanguage, out string? message) && !string.IsNullOrWhiteSpace(message);
        Uri? link = string.IsNullOrWhiteSpace(options.Link) ? null : new Uri(options.Link, UriKind.Absolute);

        return TypedResults.Ok(new SupportContactsResponse(
            string.IsNullOrWhiteSpace(options.Email) ? null : options.Email,
            link,
            hasMessage ? message : null));
    }

    private static string ResolveLanguage(string? requested, LocalizationOptions settings)
    {
        bool isSingle = string.Equals(settings.Mode, LocalizationMode.SingleLanguage, StringComparison.Ordinal);

        return !isSingle && SupportedLanguage.IsSupported(requested) ? requested! : settings.Language;
    }
}