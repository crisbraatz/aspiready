using Aspiready.Core.Common.Images;
using Aspiready.Core.Features.Accounts.Profile.Photo;
using Aspiready.Core.Features.Accounts.Profile.Photo.DeletePhotoObject;
using Aspiready.Core.Infrastructure.Storage;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Infrastructure.Storage;

namespace Aspiready.Tests.Features.Accounts.Profile.Photo.DeletePhotoObject;

[Trait("Category", "Integration")]
public sealed class DeletePhotoObjectTests
{
    [Fact]
    public async Task TheHandlerDeletesTheObjectAndIsIdempotent()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ObjectStorage storage = StorageTestSupport.Create(fixture);
        string key = AccountPhoto.ObjectKey(Guid.NewGuid(), Guid.NewGuid());
        using MemoryStream content = new([1, 2, 3]);
        await storage.PutAsync(key, content, ImageFormat.Png, cancellationToken).ConfigureAwait(true);
        DeletePhotoObjectCommand command = new(key);

        await DeletePhotoObjectHandler.HandleAsync(command, storage, cancellationToken).ConfigureAwait(true);
        await DeletePhotoObjectHandler.HandleAsync(command, storage, cancellationToken).ConfigureAwait(true);

        Assert.Null(await storage.OpenReadAsync(key, cancellationToken).ConfigureAwait(true));
    }
}