using System.Globalization;
using System.Text;

using Aspiready.Core.Common.Text;

namespace Aspiready.Core.Features.Organizations;

public static class OrganizationName
{
    public const int MaxLength = 100;

    public static string Clean(string name)
    {
        return Whitespace.Collapse(name);
    }

    public static string Normalize(string name)
    {
        return Clean(name).Normalize(NormalizationForm.FormC).ToUpper(CultureInfo.InvariantCulture);
    }

    public static bool HasForbiddenCharacter(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return TextCharacters.HasControlCharacter(name, allowLineBreaks: false) || TextCharacters.HasBidirectionalCharacter(name);
    }
}