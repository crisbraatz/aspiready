using System.Text;

using Aspiready.Core.Infrastructure.Storage;

namespace Aspiready.Tests.Infrastructure.Storage;

[Trait("Category", "Integration")]
public sealed class ObjectStorageTests
{
    private const string UnreachableUrl = "http://127.0.0.1:1";

    [Fact]
    public async Task PutOpenReadAndDeleteRoundTrip()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ObjectStorage storage = StorageTestSupport.Create(fixture);
        string key = $"orgs/{Guid.NewGuid():N}/logo/{Guid.NewGuid():N}";
        byte[] content = Encoding.UTF8.GetBytes("logo bytes");

        using (MemoryStream upload = new(content))
        {
            await storage.PutAsync(key, upload, "image/png", cancellationToken).ConfigureAwait(true);
        }

        using (StoredObject? stored = await storage.OpenReadAsync(key, cancellationToken).ConfigureAwait(true))
        {
            Assert.NotNull(stored);
            using MemoryStream downloaded = new();
            await stored.Content.CopyToAsync(downloaded, cancellationToken).ConfigureAwait(true);

            Assert.Equal("image/png", stored.ContentType);
            Assert.Equal(content.Length, stored.Length);
            Assert.Equal(content, downloaded.ToArray());
        }

        await storage.DeleteAsync(key, cancellationToken).ConfigureAwait(true);

        Assert.Null(await storage.OpenReadAsync(key, cancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task DeletingAMissingObjectSucceeds()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ObjectStorage storage = StorageTestSupport.Create(fixture);

        await storage.DeleteAsync($"missing/{Guid.NewGuid():N}", TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    [Fact]
    public async Task EnsureBucketCreatesTheBucketOnceAndIsIdempotent()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ObjectStorage storage = StorageTestSupport.Create(fixture, bucket: "ensure-" + Guid.NewGuid().ToString("N"));

        Assert.False(await storage.CanReachBucketAsync(cancellationToken).ConfigureAwait(true));

        await storage.EnsureBucketAsync(cancellationToken).ConfigureAwait(true);
        await storage.EnsureBucketAsync(cancellationToken).ConfigureAwait(true);

        Assert.True(await storage.CanReachBucketAsync(cancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task UnreachableStorageSurfacesAsObjectStorageUnavailable()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ObjectStorage storage = StorageTestSupport.Create(fixture, UnreachableUrl);
        using MemoryStream upload = new([1, 2, 3]);

        _ = await Assert.ThrowsAsync<ObjectStorageUnavailableException>(() => storage.PutAsync("any", upload, "image/png", cancellationToken)).ConfigureAwait(true);
        _ = await Assert.ThrowsAsync<ObjectStorageUnavailableException>(() => storage.OpenReadAsync("any", cancellationToken)).ConfigureAwait(true);
        _ = await Assert.ThrowsAsync<ObjectStorageUnavailableException>(() => storage.DeleteAsync("any", cancellationToken)).ConfigureAwait(true);
        Assert.False(await storage.CanReachBucketAsync(cancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task EnsureBucketGivesUpAfterTheBootstrapTimeout()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ObjectStorage storage = StorageTestSupport.Create(fixture, UnreachableUrl, bootstrapTimeout: TimeSpan.FromMilliseconds(600));

        _ = await Assert.ThrowsAsync<ObjectStorageUnavailableException>(() => storage.EnsureBucketAsync(TestContext.Current.CancellationToken)).ConfigureAwait(true);
    }

    [Fact]
    public async Task CancellationIsNotReportedAsStorageUnavailable()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ObjectStorage storage = StorageTestSupport.Create(fixture);
        using CancellationTokenSource cancelled = new();
        await cancelled.CancelAsync().ConfigureAwait(true);

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => storage.OpenReadAsync("any", cancelled.Token)).ConfigureAwait(true);
    }
}