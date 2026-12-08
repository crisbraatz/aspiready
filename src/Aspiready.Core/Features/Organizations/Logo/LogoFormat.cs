namespace Aspiready.Core.Features.Organizations.Logo;

public static class LogoFormat
{
    public const string Png = "image/png";

    public const string Jpeg = "image/jpeg";

    public const string WebP = "image/webp";

    public const int MaxBytes = 1_048_576;

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];

    private static readonly byte[] RiffSignature = "RIFF"u8.ToArray();

    private static readonly byte[] WebPSignature = "WEBP"u8.ToArray();

    public static string? Detect(ReadOnlySpan<byte> content)
    {
        if (content.StartsWith(PngSignature))
        {
            return Png;
        }

        if (content.StartsWith(JpegSignature))
        {
            return Jpeg;
        }

        bool isWebP = content.Length >= 12 && content.StartsWith(RiffSignature) && content[8..].StartsWith(WebPSignature);

        return isWebP ? WebP : null;
    }
}