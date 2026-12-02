namespace Aspiready.Api.Features.Platform.Localization.GetLocalizationSettings;

/// <summary>
/// How the site is localized.
/// </summary>
/// <param name="Mode">Either <c>single</c> (one fixed language) or <c>multi</c> (the visitor can switch language).</param>
/// <param name="Languages">The languages the site offers, as locale codes such as <c>en</c>, <c>pt-BR</c> and <c>es</c>.</param>
/// <param name="DefaultLanguage">The language used when the visitor has not chosen one.</param>
internal sealed record LocalizationSettingsResponse(string Mode, IReadOnlyList<string> Languages, string DefaultLanguage);