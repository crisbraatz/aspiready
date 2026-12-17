using Aspiready.Core.Features.Organizations.Logo;

namespace Aspiready.Tests.Features.Organizations.Logo;

[Trait("Category", "Unit")]
public sealed class OrganizationLogoTests
{
    [Fact]
    public void ObjectKeysComeFromIdsOnly()
    {
        Guid organizationId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        Guid objectId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

        Assert.Equal("orgs/11111111222233334444555555555555/logo/aaaaaaaabbbbccccddddeeeeeeeeeeee", OrganizationLogo.ObjectKey(organizationId, objectId));
    }
}