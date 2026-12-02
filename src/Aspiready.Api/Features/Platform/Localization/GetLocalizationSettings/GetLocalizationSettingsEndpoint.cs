using Aspiready.Core.Common.Localization;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace Aspiready.Api.Features.Platform.Localization.GetLocalizationSettings;

internal static class GetLocalizationSettingsEndpoint
{
    public static IEndpointRouteBuilder MapGetLocalizationSettings(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        _ = endpoints.MapGet("/api/localization", Handle)
            .WithName("GetLocalizationSettings")
            .WithTags("Localization");

        return endpoints;
    }

    /// <summary>
    /// Gets how the site is localized.
    /// </summary>
    /// <remarks>
    /// In <c>single</c> mode the list holds only the configured language. In <c>multi</c> mode it holds every supported language.
    /// </remarks>
    /// <param name="options">The localization settings of the installation.</param>
    /// <response code="200">The localization settings.</response>
    internal static Ok<LocalizationSettingsResponse> Handle(IOptions<LocalizationOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        LocalizationOptions settings = options.Value;
        bool isSingle = string.Equals(settings.Mode, LocalizationMode.SingleLanguage, StringComparison.Ordinal);
        IReadOnlyList<string> languages = isSingle ? [settings.Language] : SupportedLanguage.All;

        return TypedResults.Ok(new LocalizationSettingsResponse(settings.Mode, languages, settings.Language));
    }
}