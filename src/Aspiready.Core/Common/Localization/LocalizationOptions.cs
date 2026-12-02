namespace Aspiready.Core.Common.Localization;

public sealed class LocalizationOptions
{
    public const string SectionName = "Localization";

    public string Mode { get; set; } = LocalizationMode.MultiLanguage;

    public string Language { get; set; } = SupportedLanguage.English;
}