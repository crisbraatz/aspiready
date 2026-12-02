using Aspiready.Core.Common.Localization;

using Microsoft.Net.Http.Headers;

namespace Aspiready.Api.Features.Invitations.Acceptance;

internal static class PageLanguage
{
    public static string? Resolve(string? pageLocale, HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (SupportedLanguage.IsSupported(pageLocale))
        {
            return pageLocale;
        }

        IList<StringWithQualityHeaderValue> accepted = request.GetTypedHeaders().AcceptLanguage;

        return accepted
            .OrderByDescending(language => language.Quality ?? 1.0)
            .Select(language => Match(language.Value.Value))
            .FirstOrDefault(language => language is not null);
    }

    private static string? Match(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return null;
        }

        string? exact = SupportedLanguage.All.FirstOrDefault(language => string.Equals(language, tag, StringComparison.OrdinalIgnoreCase));

        if (exact is not null)
        {
            return exact;
        }

        string primary = tag.Split('-')[0];

        return SupportedLanguage.All.FirstOrDefault(language => string.Equals(language.Split('-')[0], primary, StringComparison.OrdinalIgnoreCase));
    }
}