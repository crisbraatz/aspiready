namespace Aspiready.Core.Features.Accounts.Notifications.SendSecurityNotificationEmail;

public enum SecurityNotificationKind
{
    TotpEnabled,
    TotpDisabled,
    AccountRecovered,
    RecoveryKeyRegenerated,
}