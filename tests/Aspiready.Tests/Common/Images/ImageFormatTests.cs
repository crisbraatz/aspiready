using Aspiready.Core.Common.Images;

namespace Aspiready.Tests.Common.Images;

[Trait("Category", "Unit")]
public sealed class ImageFormatTests
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0];

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10];

    private static readonly byte[] WebP = [.. "RIFF"u8, 0x10, 0, 0, 0, .. "WEBP"u8, .. "VP8 "u8];

    [Fact]
    public void LeadingBytesDecideTheFormat()
    {
        Assert.Equal(ImageFormat.Png, ImageFormat.Detect(Png));
        Assert.Equal(ImageFormat.Jpeg, ImageFormat.Detect(Jpeg));
        Assert.Equal(ImageFormat.WebP, ImageFormat.Detect(WebP));
    }

    [Fact]
    public void OtherContentIsNotAccepted()
    {
        Assert.Null(ImageFormat.Detect([]));
        Assert.Null(ImageFormat.Detect("GIF89a"u8));
        Assert.Null(ImageFormat.Detect("<svg xmlns=\"http://www.w3.org/2000/svg\"/>"u8));
        Assert.Null(ImageFormat.Detect("%PDF-1.7"u8));
        Assert.Null(ImageFormat.Detect([.. "RIFF"u8, 0x10, 0, 0, 0, .. "WAVE"u8]));
        Assert.Null(ImageFormat.Detect(Png.AsSpan(0, 4)));
    }

    [Fact]
    public void TheLimitIsOneMebibyte()
    {
        Assert.Equal(1_048_576, ImageFormat.MaxBytes);
    }
}