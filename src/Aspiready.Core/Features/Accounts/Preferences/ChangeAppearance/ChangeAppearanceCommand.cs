namespace Aspiready.Core.Features.Accounts.Preferences.ChangeAppearance;

public sealed record ChangeAppearanceCommand(Guid AccountId, string Appearance, string? ClientAddress);