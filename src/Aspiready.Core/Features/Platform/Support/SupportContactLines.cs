using System.Globalization;

namespace Aspiready.Core.Features.Platform.Support;

public static class SupportContactLines
{
    public static string[] For(SupportOptions support, string language, CultureInfo culture, Func<string, CultureInfo, string> resource)
    {
        ArgumentNullException.ThrowIfNull(support);
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(resource);

        List<string> lines = [];

        if (support.Message.TryGetValue(language, out string? message) && !string.IsNullOrWhiteSpace(message))
        {
            lines.Add(message);
        }

        if (!string.IsNullOrWhiteSpace(support.Email))
        {
            lines.Add(string.Format(culture, resource("SupportEmail", culture), support.Email));
        }

        if (!string.IsNullOrWhiteSpace(support.Link))
        {
            lines.Add(string.Format(culture, resource("SupportLink", culture), support.Link));
        }

        return lines.Count == 0 ? [resource("SupportAdministrator", culture)] : [.. lines];
    }
}