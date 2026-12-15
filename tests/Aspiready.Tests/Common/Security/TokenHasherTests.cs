using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts.Email;

namespace Aspiready.Tests.Common.Security;

[Trait("Category", "Unit")]
public sealed class TokenHasherTests
{
    [Fact]
    public void EqualValuesMatchAndAnyDifferenceDoesNot()
    {
        string hash = TokenHasher.Hash("secret");

        Assert.True(TokenHasher.AreEqual(hash, TokenHasher.Hash("secret")));
        Assert.False(TokenHasher.AreEqual(hash, TokenHasher.Hash("Secret")));
        Assert.False(TokenHasher.AreEqual(hash, hash[..^1]));
        Assert.False(TokenHasher.AreEqual(hash, hash + "0"));
        Assert.False(TokenHasher.AreEqual(hash, right: null));
        Assert.False(TokenHasher.AreEqual(left: null, hash));
        Assert.False(TokenHasher.AreEqual(left: null, right: null));
    }

    [Fact]
    public void TheEmailChangeCodeHashIsBoundToTheChangeAndComparesByValue()
    {
        Guid change = Guid.CreateVersion7();
        string stored = EmailChangeCode.Hash(change, "123456");

        Assert.True(TokenHasher.AreEqual(stored, EmailChangeCode.Hash(change, "123456")));
        Assert.False(TokenHasher.AreEqual(stored, EmailChangeCode.Hash(change, "123457")));
        Assert.False(TokenHasher.AreEqual(stored, EmailChangeCode.Hash(Guid.CreateVersion7(), "123456")));
    }
}