namespace Aspiready.Api.Features.Platform.Accounts.ListPlatformAccounts;

/// <summary>
/// An account as the platform administrators see it in the list.
/// </summary>
/// <param name="AccountId">The identifier of the account.</param>
/// <param name="Name">The account name.</param>
/// <param name="Email">The account e-mail address.</param>
/// <param name="Status">Either <c>active</c> or <c>blocked</c>.</param>
/// <param name="CreatedAt">When the account was created.</param>
/// <param name="LastAccessAt">When the account was last used to access the platform. Null when it never was.</param>
/// <param name="PhotoVersion">The version of the photo for <c>GET /api/accounts/{accountId}/photo?v=</c>. Null when the account has no photo.</param>
internal sealed record PlatformAccountResponse(Guid AccountId, string Name, string Email, string Status, DateTimeOffset CreatedAt, DateTimeOffset? LastAccessAt, Guid? PhotoVersion);