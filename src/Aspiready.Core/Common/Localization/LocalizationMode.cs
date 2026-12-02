namespace Aspiready.Core.Common.Localization;

public static class LocalizationMode
{
    public const string SingleLanguage = "single";

    public const string MultiLanguage = "multi";

    public static bool IsSupported(string? mode)
    {
        return string.Equals(mode, SingleLanguage, StringComparison.Ordinal) || string.Equals(mode, MultiLanguage, StringComparison.Ordinal);
    }
}