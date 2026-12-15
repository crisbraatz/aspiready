namespace Aspiready.Api.Features.Accounts.Preferences.ChangeAppearance;

/// <summary>
/// The appearance of the pages for the signed-in account.
/// </summary>
/// <param name="Appearance">Either <c>System</c>, <c>Light</c> or <c>Dark</c>.</param>
internal sealed record ChangeAppearanceRequest(string? Appearance);