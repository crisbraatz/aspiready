using Aspiready.Core.Common.Images;
using Aspiready.Core.Features.Organizations.Logo;
using Aspiready.Core.Features.Organizations.Logo.DeleteLogoObject;
using Aspiready.Core.Infrastructure.Storage;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Infrastructure.Storage;

namespace Aspiready.Tests.Features.Organizations.Logo;

[Trait("Category", "Integration")]
public sealed class DeleteLogoObjectTests
{
    [Fact]
    public async Task TheHandlerDeletesTheObjectAndIsIdempotent()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ObjectStorage storage = StorageTestSupport.Create(fixture);
        string key = OrganizationLogo.ObjectKey(Guid.NewGuid(), Guid.NewGuid());
        using MemoryStream content = new([1, 2, 3]);
        await storage.PutAsync(key, content, ImageFormat.Png, cancellationToken).ConfigureAwait(true);
        DeleteLogoObjectCommand command = new(key);

        await DeleteLogoObjectHandler.HandleAsync(command, storage, cancellationToken).ConfigureAwait(true);
        await DeleteLogoObjectHandler.HandleAsync(command, storage, cancellationToken).ConfigureAwait(true);

        Assert.Null(await storage.OpenReadAsync(key, cancellationToken).ConfigureAwait(true));
    }
}