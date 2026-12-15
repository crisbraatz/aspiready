using Aspiready.Core.Features.Accounts.Profile.Photo;

namespace Aspiready.Tests.Features.Accounts.Profile.Photo;

public sealed class AccountPhotoTests
{
    [Fact]
    [Trait("Category", "Unit")]
    public void TheObjectKeyIsScopedToTheAccountWithoutSeparators()
    {
        Guid accountId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        Guid objectId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

        string key = AccountPhoto.ObjectKey(accountId, objectId);

        Assert.Equal("accounts/11111111222233334444555555555555/photo/aaaaaaaabbbbccccddddeeeeeeeeeeee", key);
    }
}