using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts.Sessions;

namespace Aspiready.Tests.Features.Accounts.Sessions;

[Trait("Category", "Unit")]
public sealed class SessionTokenTests
{
    [Fact]
    public void ATokenCarriesThirtyTwoRandomBytesAsBase64Url()
    {
        string token = SessionToken.Generate();

        Assert.Matches("^[A-Za-z0-9_-]{43}$", token);
    }

    [Fact]
    public void EveryTokenIsDifferent()
    {
        HashSet<string> tokens = [.. Enumerable.Range(0, 100).Select(_ => SessionToken.Generate())];

        Assert.Equal(100, tokens.Count);
    }

    [Fact]
    public void TheHashIsTheSharedSha256HashAndDiffersFromTheToken()
    {
        string token = SessionToken.Generate();

        string hash = SessionToken.Hash(token);

        Assert.Equal(TokenHasher.Hash(token), hash, StringComparer.Ordinal);
        Assert.NotEqual(token, hash, StringComparer.Ordinal);
        Assert.Equal(44, hash.Length);
    }
}