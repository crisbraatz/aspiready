namespace Aspiready.Core.Features.Accounts.Security.GetAccountSecurity;

public sealed record GetAccountSecurityResult(
    GetAccountSecurityOutcome Outcome,
    string? Name,
    string? Email,
    bool TotpEnabled,
    DateTimeOffset? RecoveryKeyCreatedAt,
    bool RecoveryKeyAcknowledged,
    bool IsPlatformAdministrator)
{
    public static GetAccountSecurityResult NotFound { get; } = new(GetAccountSecurityOutcome.AccountNotFound, Name: null, Email: null, TotpEnabled: false, RecoveryKeyCreatedAt: null, RecoveryKeyAcknowledged: false, IsPlatformAdministrator: false);
}