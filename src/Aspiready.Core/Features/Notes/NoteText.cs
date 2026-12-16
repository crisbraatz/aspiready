using Aspiready.Core.Common.Text;

namespace Aspiready.Core.Features.Notes;

public static class NoteText
{
    public const int ExcerptLength = 160;

    private const string Ellipsis = "…";

    public static string CleanTitle(string title)
    {
        ArgumentNullException.ThrowIfNull(title);

        return title.Trim();
    }

    public static string CleanBody(string body)
    {
        ArgumentNullException.ThrowIfNull(body);

        return body.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').TrimEnd();
    }

    public static string CleanSearch(string? search)
    {
        return (search ?? string.Empty).Trim();
    }

    public static bool HasForbiddenCharacter(string value, bool allowLineBreaks)
    {
        ArgumentNullException.ThrowIfNull(value);

        return value.Any(character => IsBidirectionalOverride(character) || (char.IsControl(character) && !(allowLineBreaks && character is '\n' or '\t')));
    }

    public static string Excerpt(string body)
    {
        ArgumentNullException.ThrowIfNull(body);

        string collapsed = Whitespace.Collapse(body);

        if (collapsed.Length <= ExcerptLength)
        {
            return collapsed;
        }

        int length = char.IsHighSurrogate(collapsed[ExcerptLength - 1]) ? ExcerptLength - 1 : ExcerptLength;

        return collapsed[..length].TrimEnd() + Ellipsis;
    }

    private static bool IsBidirectionalOverride(char character)
    {
        return character is (>= '‪' and <= '‮') or (>= '⁦' and <= '⁩');
    }
}