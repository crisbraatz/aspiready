namespace Aspiready.Api.Features.Accounts.Security.GetAccountSecurity;

/// <summary>
/// The security summary of the signed-in account.
/// </summary>
/// <param name="Name">The display name of the account.</param>
/// <param name="Email">The e-mail address of the account.</param>
/// <param name="TotpEnabled">Whether sign-in and sensitive operations ask for a TOTP code.</param>
/// <param name="RecoveryKeyCreatedAt">When the current recovery key was created. It is null for an account without a recovery key.</param>
/// <param name="RecoveryKeyAcknowledged">Whether the person confirmed that the current recovery key was saved. A new or replaced key starts as not acknowledged.</param>
/// <param name="IsPlatformAdministrator">Whether the account administers the installation, so the client shows the platform links.</param>
internal sealed record AccountSecurityResponse(string Name, string Email, bool TotpEnabled, DateTimeOffset? RecoveryKeyCreatedAt, bool RecoveryKeyAcknowledged, bool IsPlatformAdministrator);