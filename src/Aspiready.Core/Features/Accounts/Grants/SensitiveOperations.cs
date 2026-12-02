namespace Aspiready.Core.Features.Accounts.Grants;

public static class SensitiveOperations
{
    public const string TotpEnable = "totp.enable";

    public const string TotpDisable = "totp.disable";

    public static bool IsKnown(string? action)
    {
        return action is TotpEnable or TotpDisable;
    }
}