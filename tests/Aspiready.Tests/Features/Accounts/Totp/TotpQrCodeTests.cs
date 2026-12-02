using System.Text;
using System.Xml.Linq;

using Aspiready.Core.Features.Accounts.Totp;

namespace Aspiready.Tests.Features.Accounts.Totp;

[Trait("Category", "Unit")]
public sealed class TotpQrCodeTests
{
    private const string Prefix = "data:image/svg+xml;base64,";

    private const string Uri = "otpauth://totp/aspiready:person%40example.test?secret=JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP&issuer=aspiready&digits=6&period=30";

    [Fact]
    public void TheResultIsAnSvgDataUri()
    {
        string dataUri = TotpQrCode.RenderSvg(Uri);

        Assert.StartsWith(Prefix, dataUri, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDecodedImageIsValidSvgWithoutExternalReferencesOrScripts()
    {
        string svg = Decode(TotpQrCode.RenderSvg(Uri));

        XElement root = XDocument.Parse(svg).Root!;

        Assert.Equal("svg", root.Name.LocalName, StringComparer.Ordinal);
        Assert.DoesNotContain("http://www.w3.org/1999/xlink", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("href", svg, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<script", svg, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<image", svg, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret=", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSameInputAlwaysGivesTheSameImage()
    {
        Assert.Equal(TotpQrCode.RenderSvg(Uri), TotpQrCode.RenderSvg(Uri), StringComparer.Ordinal);
        Assert.NotEqual(TotpQrCode.RenderSvg(Uri), TotpQrCode.RenderSvg(Uri + "&x=1"), StringComparer.Ordinal);
    }

    [Fact]
    public void AnEmptyInputIsRejected()
    {
        _ = Assert.Throws<ArgumentException>(() => TotpQrCode.RenderSvg(string.Empty));
    }

    private static string Decode(string dataUri)
    {
        return Encoding.UTF8.GetString(Convert.FromBase64String(dataUri[Prefix.Length..]));
    }
}