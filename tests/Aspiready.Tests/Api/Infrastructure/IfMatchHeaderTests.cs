extern alias ApiAssembly;

using ApiAssembly::Aspiready.Api.Infrastructure;

namespace Aspiready.Tests.Api.Infrastructure;

public sealed class IfMatchHeaderTests
{
    [Theory]
    [Trait("Category", "Unit")]
    [InlineData("1", 1)]
    [InlineData("\"7\"", 7)]
    [InlineData(" 42 ", 42)]
    [InlineData("2147483647", int.MaxValue)]
    public void ACounterIsParsedWithOrWithoutQuotes(string value, int expected)
    {
        Assert.Equal(expected, IfMatchHeader.ParseCounter(value));
    }

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("1.5")]
    [InlineData("2147483648")]
    public void AMissingZeroNegativeOrMalformedCounterIsNull(string? value)
    {
        Assert.Null(IfMatchHeader.ParseCounter(value));
    }
}