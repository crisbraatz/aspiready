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

    [GeneratedRegex("^([0-9A-HJKMNP-TV-Z]{4}-){7}[0-9A-HJKMNP-TV-Z]{4}$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Shape();
}