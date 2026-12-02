namespace Aspiready.Api.Features.Accounts.Totp.DisableTotp;

/// <summary>
/// Turns TOTP off.
/// </summary>
/// <param name="GrantId">The grant of the <c>totp.disable</c> ceremony.</param>
internal sealed record DisableTotpRequest(Guid? GrantId);