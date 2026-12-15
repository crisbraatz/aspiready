using Aspiready.Core.Common.Text;

namespace Aspiready.Tests.Common.Text;

[Trait("Category", "Unit")]
public sealed class WhitespaceTests
{
    [Theory]
    [InlineData("  Ana  ", "Ana")]
    [InlineData("Ana    Maria \t Silva", "Ana Maria Silva")]
    [InlineData("Ana\r\nSilva", "Ana Silva")]
    [InlineData("   ", "")]
    public void CollapseTrimsAndReplacesRunsOfWhitespaceWithOneSpace(string value, string expected)
    {
        Assert.Equal(expected, Whitespace.Collapse(value));
    }

    [Fact]
    public void CollapseRejectsNull()
    {
        _ = Assert.Throws<ArgumentNullException>(() => Whitespace.Collapse(null!));
    }
}