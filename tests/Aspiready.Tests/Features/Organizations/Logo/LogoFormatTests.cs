using Aspiready.Core.Features.Organizations.Logo;

namespace Aspiready.Tests.Features.Organizations.Logo;

public sealed class LogoFormatTests
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0];

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10];

    private static readonly byte[] WebP = [.. "RIFF"u8, 0x10, 0, 0, 0, .. "WEBP"u8, .. "VP8 "u8];

    [Fact]
    public void LeadingBytesDecideTheFormat()
    {
        Assert.Equal(LogoFormat.Png, LogoFormat.Detect(Png));
        Assert.Equal(LogoFormat.Jpeg, LogoFormat.Detect(Jpeg));
        Assert.Equal(LogoFormat.WebP, LogoFormat.Detect(WebP));
    }

    [Fact]
    public void OtherContentIsNotAccepted()
    {
        Assert.Null(LogoFormat.Detect([]));
        Assert.Null(LogoFormat.Detect("GIF89a"u8));
        Assert.Null(LogoFormat.Detect("<svg xmlns=\"http://www.w3.org/2000/svg\"/>"u8));
        Assert.Null(LogoFormat.Detect("%PDF-1.7"u8));
        Assert.Null(LogoFormat.Detect([.. "RIFF"u8, 0x10, 0, 0, 0, .. "WAVE"u8]));
        Assert.Null(LogoFormat.Detect(Png.AsSpan(0, 4)));
    }

    [Fact]
    public void TheLimitIsOneMebibyte()
    {
        Assert.Equal(1_048_576, LogoFormat.MaxBytes);
    }

    [Fact]
    public void ObjectKeysComeFromIdsOnly()
    {
        Guid organizationId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        Guid objectId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

        Assert.Equal("orgs/11111111222233334444555555555555/logo/aaaaaaaabbbbccccddddeeeeeeeeeeee", OrganizationLogo.ObjectKey(organizationId, objectId));
    }
}