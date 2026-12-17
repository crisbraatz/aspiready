namespace Aspiready.Core.Common.Text;

public static class TextCharacters
{
    public static bool HasControlCharacter(string value, bool allowLineBreaks = false)
    {
        ArgumentNullException.ThrowIfNull(value);

        return value.Any(character => char.IsControl(character) && !(allowLineBreaks && character is '\n' or '\t'));
    }

    public static bool HasBidirectionalControl(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return value.Any(IsBidirectionalControl);
    }

    public static bool HasBidirectionalCharacter(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return value.Any(IsBidirectionalCharacter);
    }

    private static bool IsBidirectionalControl(char character)
    {
        return character is (>= '\u202A' and <= '\u202E') or (>= '\u2066' and <= '\u2069');
    }

    private static bool IsBidirectionalCharacter(char character)
    {
        return IsBidirectionalControl(character) || character is '\u061C' or '\u200E' or '\u200F';
    }
}