using Aspiready.Core.Common.Localization;

namespace Aspiready.Api.Infrastructure;

internal static class RequestLanguage
{
    public static string Resolve(LocalizationOptions options, string? requested)
    {
        ArgumentNullException.ThrowIfNull(options);

        return string.Equals(options.Mode, LocalizationMode.SingleLanguage, StringComparison.Ordinal) ? options.Language : requested ?? string.Empty;
    }
}