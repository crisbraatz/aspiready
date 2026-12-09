using System.Globalization;

namespace Aspiready.Api.Infrastructure;

internal static class IfMatchHeader
{
    public const string Name = "If-Match";

    public static uint? ParseVersion(string? value)
    {
        return uint.TryParse(Unquote(value), NumberStyles.None, CultureInfo.InvariantCulture, out uint version) ? version : null;
    }

    public static int? ParseCounter(string? value)
    {
        return int.TryParse(Unquote(value), NumberStyles.None, CultureInfo.InvariantCulture, out int counter) && counter > 0 ? counter : null;
    }

    private static string Unquote(string? value)
    {
        return (value ?? string.Empty).Trim().Trim('"');
    }
}