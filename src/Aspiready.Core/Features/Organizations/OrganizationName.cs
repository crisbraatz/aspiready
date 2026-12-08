using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Aspiready.Core.Features.Organizations;

public static partial class OrganizationName
{
    public const int MaxLength = 100;

    public static string Clean(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return WhitespaceRun().Replace(name.Trim(), " ");
    }

    public static string Normalize(string name)
    {
        return Clean(name).Normalize(NormalizationForm.FormC).ToUpper(CultureInfo.InvariantCulture);
    }

    [GeneratedRegex(@"\s+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WhitespaceRun();
}