using Aspiready.Core.Features.Accounts.Recovery;

namespace Aspiready.Tests.Features.Accounts.Recovery;

public sealed class RecoveryCodeTests
{
    [Fact]
    [Trait("Category", "Unit")]
    public void ACodeHasSixDigitsIncludingLeadingZeros()
    {
        string[] codes = [.. Enumerable.Range(0, 3000).Select(_ => RecoveryCode.Generate())];

        Assert.All(codes, code => Assert.Equal(RecoveryCode.Length, code.Length));
        Assert.All(codes, code => Assert.All(code, character => Assert.True(char.IsAsciiDigit(character))));
        Assert.Contains(codes, code => code[0] == '0');
        Assert.True(codes.Distinct(StringComparer.Ordinal).Count() > 1000);
    }

    [Theory]
    [InlineData("123456", "123456")]
    [InlineData(" 123 456 ", "123456")]
    [InlineData("123\t456\n", "123456")]
    [InlineData("000000", "000000")]
    [Trait("Category", "Unit")]
    public void NormalizationKeepsSixDigitsAndDropsWhitespace(string typed, string expected)
    {
        Assert.Equal(expected, RecoveryCode.Normalize(typed));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12a456")]
    [InlineData("12-456")]
    [InlineData("１２３４５６")]
    [Trait("Category", "Unit")]
    public void NormalizationRejectsWhatIsNotACode(string? typed)
    {
        Assert.Null(RecoveryCode.Normalize(typed));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void TheHashBindsTheCodeToItsRecoveryAndNeverContainsTheCode()
    {
        Guid recovery = Guid.CreateVersion7();

        string hash = RecoveryCode.Hash(recovery, "123456");

        Assert.Equal(hash, RecoveryCode.Hash(recovery, "123456"));
        Assert.NotEqual(hash, RecoveryCode.Hash(Guid.CreateVersion7(), "123456"), StringComparer.Ordinal);
        Assert.NotEqual(hash, RecoveryCode.Hash(recovery, "123457"), StringComparer.Ordinal);
        Assert.DoesNotContain("123456", hash, StringComparison.Ordinal);
        Assert.True(hash.Length <= AccountRecoveryConfiguration.HashMaxLength);
    }
}