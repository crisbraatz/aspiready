using System.Text.RegularExpressions;

using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts.RecoveryKey;

namespace Aspiready.Tests.Features.Accounts.RecoveryKey;

public sealed partial class RecoveryKeyGeneratorTests
{
    [Fact]
    [Trait("Category", "Unit")]
    public void TheKeyHasEightGroupsOfFourCrockfordCharacters()
    {
        GeneratedRecoveryKey key = RecoveryKeyGenerator.Generate();

        Assert.Matches(Shape(), key.Value);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void OnlyTheHashOfTheKeyIsDerivedAndItNeverContainsTheKey()
    {
        GeneratedRecoveryKey key = RecoveryKeyGenerator.Generate();
        string normalized = key.Value.Replace("-", string.Empty, StringComparison.Ordinal);

        Assert.Equal(TokenHasher.Hash(normalized), key.Hash);
        Assert.DoesNotContain(normalized, key.Hash, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void KeysAreUnique()
    {
        string[] keys = [.. Enumerable.Range(0, 200).Select(_ => RecoveryKeyGenerator.Generate().Value)];

        Assert.Equal(keys.Length, keys.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void AGeneratedKeyNormalizesToItsOwnHashInput()
    {
        GeneratedRecoveryKey key = RecoveryKeyGenerator.Generate();

        string? normalized = RecoveryKeyGenerator.Normalize(key.Value);

        Assert.NotNull(normalized);
        Assert.Equal(32, normalized.Length);
        Assert.Equal(key.Hash, TokenHasher.Hash(normalized));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [Trait("Category", "Unit")]
    public void NormalizationIgnoresCaseHyphensAndWhitespace(bool lowerCase, bool spaced)
    {
        GeneratedRecoveryKey key = RecoveryKeyGenerator.Generate();
        string typed = spaced ? $"  {key.Value.Replace("-", " \t", StringComparison.Ordinal)}\n" : key.Value;
        typed = lowerCase ? new string([.. typed.Select(character => char.IsAsciiLetterUpper(character) ? (char)(character | 0x20) : character)]) : typed;

        Assert.Equal(key.Value.Replace("-", string.Empty, StringComparison.Ordinal), RecoveryKeyGenerator.Normalize(typed));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ABCD-EFGH")]
    [InlineData("ILOU-ILOU-ILOU-ILOU-ILOU-ILOU-ILOU-ILOU")]
    [InlineData("0123-4567-89AB-CDEF-GHJK-MNPQ-RSTV-WXYZ-0")]
    [InlineData("0123-4567-89AB-CDEF-GHJK-MNPQ-RSTV-WXY!")]
    [InlineData("０１２３-4567-89AB-CDEF-GHJK-MNPQ-RSTV-WXYZ")]
    [Trait("Category", "Unit")]
    public void NormalizationRejectsWhatIsNotAKey(string? typed)
    {
        Assert.Null(RecoveryKeyGenerator.Normalize(typed));
    }

    [GeneratedRegex("^([0-9A-HJKMNP-TV-Z]{4}-){7}[0-9A-HJKMNP-TV-Z]{4}$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Shape();
}