namespace Aspiready.Core.Common.Localization;

public static class SupportedLanguage
{
    public const string English = "en";

    public const string PortugueseBrazil = "pt-BR";

    public const string Spanish = "es";

    public static IReadOnlyList<string> All { get; } = [English, PortugueseBrazil, Spanish];

    public static bool IsSupported(string? language)
    {
        return language is not null && All.Contains(language, StringComparer.Ordinal);
    }
}