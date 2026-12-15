using Aspiready.Core.Common.Images;

namespace Aspiready.Tests.Common.Images;

[Trait("Category", "Unit")]
public sealed class ImageContentTests
{
    [Fact]
    public async Task ASmallBodyIsReadWhole()
    {
        byte[] body = [1, 2, 3, 4];
        using MemoryStream source = new(body);

        byte[] content = await ImageContent.ReadBoundedAsync(source, TestContext.Current.CancellationToken);

        Assert.Equal(body, content);
    }

    [Fact]
    public async Task ABodyOfExactlyTheLimitIsReadWhole()
    {
        using MemoryStream source = new(new byte[ImageFormat.MaxBytes]);

        byte[] content = await ImageContent.ReadBoundedAsync(source, TestContext.Current.CancellationToken);

        Assert.Equal(ImageFormat.MaxBytes, content.Length);
    }

    [Fact]
    public async Task ABodyOverTheLimitStopsJustPastItWithoutReadingTheRest()
    {
        using MemoryStream source = new(new byte[ImageFormat.MaxBytes * 4]);

        byte[] content = await ImageContent.ReadBoundedAsync(source, TestContext.Current.CancellationToken);

        Assert.True(content.Length > ImageFormat.MaxBytes);
        Assert.True(content.Length < ImageFormat.MaxBytes * 2);
        Assert.True(source.Position < source.Length);
    }

    [Fact]
    public async Task AnEmptyBodyGivesNoBytes()
    {
        using MemoryStream source = new();

        byte[] content = await ImageContent.ReadBoundedAsync(source, TestContext.Current.CancellationToken);

        Assert.Empty(content);
    }
}