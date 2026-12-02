using System.Text;

using Net.Codecrete.QrCodeGenerator;

namespace Aspiready.Core.Features.Accounts.Totp;

public static class TotpQrCode
{
    private const int Border = 4;

    private const string Foreground = "#000000";

    private const string Background = "#ffffff";

    public static string RenderSvg(string otpauthContent)
    {
        ArgumentException.ThrowIfNullOrEmpty(otpauthContent);

        QrCode code = QrCode.EncodeText(otpauthContent, QrCode.Ecc.Medium);
        string svg = code.ToSvgString(Border, Foreground, Background);

        return $"data:image/svg+xml;base64,{Convert.ToBase64String(Encoding.UTF8.GetBytes(svg))}";
    }
}