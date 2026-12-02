using System.Text;

namespace Aspiready.Tests.Support;

[Trait("Category", "Unit")]
public sealed class TotpGeneratorTests
{
    private static readonly byte[] RfcSecret = Encoding.ASCII.GetBytes("12345678901234567890");

    [Theory]
    [InlineData(59L, "287082")]
    [InlineData(1111111109L, "081804")]
    [InlineData(1111111111L, "050471")]
    [InlineData(1234567890L, "005924")]
    [InlineData(2000000000L, "279037")]
    [InlineData(20000000000L, "353130")]
    public void MatchesTheRfc6238Sha1Vectors(long unixSeconds, string expected)
    {
        string code = TotpGenerator.Generate(RfcSecret, DateTimeOffset.FromUnixTimeSeconds(unixSeconds));

        Assert.Equal(expected, code);
    }

    [Fact]
    public void DecodesBase32KeysInEitherCase()
    {
        Assert.Equal(RfcSecret, TotpGenerator.DecodeBase32("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ"));
        Assert.Equal(RfcSecret, TotpGenerator.DecodeBase32("gezdgnbvgy3tqojqgezdgnbvgy3tqojq"));
    }
}