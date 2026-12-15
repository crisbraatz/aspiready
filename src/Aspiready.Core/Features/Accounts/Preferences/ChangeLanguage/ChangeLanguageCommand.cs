namespace Aspiready.Core.Features.Accounts.Preferences.ChangeLanguage;

public sealed record ChangeLanguageCommand(Guid AccountId, string Language, IReadOnlyList<string> AllowedLanguages, string? ClientAddress);