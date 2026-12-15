namespace Aspiready.Api.Features.Accounts.Profile.GetProfile;

/// <summary>
/// The profile of the signed-in account.
/// </summary>
/// <param name="AccountId">The identifier of the account, used in <c>GET /api/accounts/{accountId}/photo?v=</c>.</param>
/// <param name="Name">The display name of the account.</param>
/// <param name="Email">The e-mail address of the account.</param>
/// <param name="PhotoVersion">The version of the photo for <c>GET /api/accounts/{accountId}/photo?v=</c>. Null when the account has no photo.</param>
/// <param name="Language">The language of pages and e-mails: <c>en</c>, <c>pt-BR</c> or <c>es</c>.</param>
/// <param name="Appearance">Either <c>System</c>, <c>Light</c> or <c>Dark</c>.</param>
/// <param name="Version">The profile version, also sent in the <c>ETag</c> header. Changes send it back in the <c>If-Match</c> header.</param>
internal sealed record ProfileResponse(Guid AccountId, string Name, string Email, Guid? PhotoVersion, string Language, string Appearance, int Version);