using System.Text;

using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;

namespace Aspiready.Tests.Infrastructure.Storage;

[Trait("Category", "Integration")]
public sealed class RustFsCompatibilityTests : IAsyncLifetime
{
    private AmazonS3Client? _client;

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);

        AmazonS3Config config = new()
        {
            ServiceURL = fixture.StorageServiceUrl,
            ForcePathStyle = true,
            AuthenticationRegion = "us-east-1",
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            Timeout = TimeSpan.FromSeconds(10),
            MaxErrorRetry = 2,
        };

        _client = new AmazonS3Client(new BasicAWSCredentials(IntegrationFixture.StorageAccessKey, IntegrationFixture.StorageSecretKey), config);
    }

    public ValueTask DisposeAsync()
    {
        _client?.Dispose();

        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task BucketCanBeCreatedAndFound()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        string bucket = NewBucketName();

        _ = await _client!.PutBucketAsync(bucket, cancellationToken).ConfigureAwait(true);
        GetBucketLocationResponse head = await _client.GetBucketLocationAsync(bucket, cancellationToken).ConfigureAwait(true);

        Assert.Equal(System.Net.HttpStatusCode.OK, head.HttpStatusCode);
    }

    [Fact]
    public async Task ObjectRoundTripsThroughPutGetAndDelete()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        string bucket = NewBucketName();
        byte[] content = Encoding.UTF8.GetBytes("logo bytes");
        const string key = "orgs/0001/logo/0002";

        _ = await _client!.PutBucketAsync(bucket, cancellationToken).ConfigureAwait(true);

        using MemoryStream upload = new(content);
        _ = await _client.PutObjectAsync(new PutObjectRequest { BucketName = bucket, Key = key, InputStream = upload, ContentType = "image/png" }, cancellationToken).ConfigureAwait(true);

        using GetObjectResponse response = await _client.GetObjectAsync(bucket, key, cancellationToken).ConfigureAwait(true);
        using MemoryStream downloaded = new();
        await response.ResponseStream.CopyToAsync(downloaded, cancellationToken).ConfigureAwait(true);

        Assert.Equal("image/png", response.Headers.ContentType);
        Assert.Equal(content, downloaded.ToArray());

        _ = await _client.DeleteObjectAsync(bucket, key, cancellationToken).ConfigureAwait(true);

        NoSuchKeyException missing = await Assert.ThrowsAsync<NoSuchKeyException>(() => _client.GetObjectAsync(bucket, key, cancellationToken)).ConfigureAwait(true);

        Assert.Equal(System.Net.HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task FreshBucketIsPrivate()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        string bucket = NewBucketName();

        _ = await _client!.PutBucketAsync(bucket, cancellationToken).ConfigureAwait(true);
        using MemoryStream upload = new(Encoding.UTF8.GetBytes("secret"));
        _ = await _client.PutObjectAsync(new PutObjectRequest { BucketName = bucket, Key = "private", InputStream = upload }, cancellationToken).ConfigureAwait(true);

        using HttpClient anonymous = new();
        using HttpResponseMessage response = await anonymous.GetAsync(new Uri($"{fixture.StorageServiceUrl}/{bucket}/private"), cancellationToken).ConfigureAwait(true);

        Assert.Equal(System.Net.HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static string NewBucketName()
    {
        return "spike-" + Guid.NewGuid().ToString("N");
    }
}