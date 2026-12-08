using System.Globalization;

namespace Aspiready.Api.Infrastructure;

internal static class IfMatchHeader
{
    public const string Name = "If-Match";

    public static uint? ParseVersion(string? value)
    {
        string trimmed = (value ?? string.Empty).Trim().Trim('"');

        return uint.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out uint version) ? version : null;
    }
}