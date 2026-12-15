using System.Text.RegularExpressions;

namespace Aspiready.Core.Common.Text;

public static partial class Whitespace
{
    public static string Collapse(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return WhitespaceRun().Replace(value.Trim(), " ");
    }

    [GeneratedRegex(@"\s+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WhitespaceRun();
}