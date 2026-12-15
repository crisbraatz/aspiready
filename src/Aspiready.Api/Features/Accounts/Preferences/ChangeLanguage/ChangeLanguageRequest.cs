namespace Aspiready.Api.Features.Accounts.Preferences.ChangeLanguage;

/// <summary>
/// The language of pages and e-mails for the signed-in account.
/// </summary>
/// <param name="Language">Either <c>en</c>, <c>pt-BR</c> or <c>es</c>. In single-language installations only the configured language is accepted.</param>
internal sealed record ChangeLanguageRequest(string? Language);