namespace Aspiready.Core.Features.Accounts.Profile;

public sealed record AccountProfile(Guid AccountId, string Name, string Email, Guid? PhotoVersion, string Language, AccountAppearance Appearance, int Version);