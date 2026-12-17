using Aspiready.Core.Features.Accounts.Grants;

namespace Aspiready.Tests.Features.Accounts.Grants;

[Trait("Category", "Unit")]
public sealed class SensitiveOperationsTests
{
    [Theory]
    [InlineData("email.change")]
    [InlineData("account.delete")]
    [InlineData("totp.enable")]
    [InlineData("platformAdministrator.revoke")]
    public void KnownOperationsAreAccepted(string action)
    {
        Assert.True(SensitiveOperations.IsKnown(action));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("email.change ")]
    [InlineData("account.rename")]
    public void OtherOperationsAreRejected(string? action)
    {
        Assert.False(SensitiveOperations.IsKnown(action));
    }

    [Fact]
    public void TheNewOperationsHaveTheirContractNames()
    {
        Assert.Equal("email.change", SensitiveOperations.EmailChange);
        Assert.Equal("account.delete", SensitiveOperations.AccountDelete);
    }

    [Fact]
    public void TheNewOperationsAreNotPlatformAdministratorChanges()
    {
        Assert.False(SensitiveOperations.IsPlatformAdministratorChange(SensitiveOperations.EmailChange));
        Assert.False(SensitiveOperations.IsPlatformAdministratorChange(SensitiveOperations.AccountDelete));
    }
}