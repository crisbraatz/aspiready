namespace Aspiready.Api.Features.Accounts.Profile.ChangeName;

/// <summary>
/// The new name of the signed-in account.
/// </summary>
/// <param name="Name">The display name; whitespace is trimmed and collapsed, 1 to 100 characters.</param>
internal sealed record ChangeNameRequest(string? Name);