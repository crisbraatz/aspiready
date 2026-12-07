using System.Security.Cryptography;

using Microsoft.AspNetCore.DataProtection;

namespace Aspiready.Core.Features.Accounts.Recovery;

public static class RecoveryPendingTotpKey
{
    public const string Purpose = "Accounts.Recovery.PendingTotpKey";

    public static IDataProtector ProtectorFor(IDataProtectionProvider provider, Guid recoveryId)
    {
        ArgumentNullException.ThrowIfNull(provider);

        return provider.CreateProtector(Purpose, recoveryId.ToString());
    }

    public static string? TryUnprotect(IDataProtectionProvider provider, AccountRecovery recovery)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(recovery);

        if (recovery.PendingTotpKey is null)
        {
            return null;
        }

        try
        {
            return ProtectorFor(provider, recovery.Id).Unprotect(recovery.PendingTotpKey);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}