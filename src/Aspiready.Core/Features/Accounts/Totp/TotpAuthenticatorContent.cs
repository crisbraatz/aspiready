using System.Globalization;

namespace Aspiready.Core.Features.Accounts.Totp;

public sealed record TotpAuthenticatorContent(string QrCode, string ManualKey, string Issuer, string AccountLabel)
{
    public static TotpAuthenticatorContent Create(string issuer, string label, string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(issuer);
        ArgumentException.ThrowIfNullOrEmpty(label);
        ArgumentException.ThrowIfNullOrEmpty(key);

        return new TotpAuthenticatorContent(TotpQrCode.RenderSvg(BuildUri(issuer, label, key)), TotpKeyFormat.Group(key), issuer, label);
    }

    private static string BuildUri(string issuer, string label, string key)
    {
        string escapedIssuer = Uri.EscapeDataString(issuer);

        return string.Create(
            CultureInfo.InvariantCulture,
            $"otpauth://totp/{escapedIssuer}:{Uri.EscapeDataString(label)}?secret={key}&issuer={escapedIssuer}&digits={TotpCodeVerifier.CodeLength}&period=30");
    }
}