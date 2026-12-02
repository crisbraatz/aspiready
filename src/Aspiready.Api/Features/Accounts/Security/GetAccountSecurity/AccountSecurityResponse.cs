namespace Aspiready.Api.Features.Accounts.Security.GetAccountSecurity;

/// <summary>
/// The security summary of the signed-in account.
/// </summary>
/// <param name="Name">The display name of the account.</param>
/// <param name="Email">The e-mail address of the account.</param>
/// <param name="TotpEnabled">Whether sign-in and sensitive operations ask for a TOTP code.</param>
internal sealed record AccountSecurityResponse(string Name, string Email, bool TotpEnabled);