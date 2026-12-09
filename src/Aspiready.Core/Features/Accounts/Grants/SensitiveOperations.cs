namespace Aspiready.Core.Features.Accounts.Grants;

public static class SensitiveOperations
{
    public const string TotpEnable = "totp.enable";

    public const string TotpDisable = "totp.disable";

    public const string RecoveryKeyRegenerate = "recoveryKey.regenerate";

    public const string PlatformAdministratorGrant = "platformAdministrator.grant";

    public const string PlatformAdministratorRevoke = "platformAdministrator.revoke";

    public static bool IsPlatformAdministratorChange(string? action)
    {
        return action is PlatformAdministratorGrant or PlatformAdministratorRevoke;
    }

    public static bool IsKnown(string? action)
    {
        return action is TotpEnable or TotpDisable or RecoveryKeyRegenerate or PlatformAdministratorGrant or PlatformAdministratorRevoke;
    }
}