using System.Diagnostics;
using System.Net;

using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;

using Microsoft.Extensions.Options;

namespace Aspiready.Core.Infrastructure.Storage;

public sealed class ObjectStorage(IAmazonS3 client, IOptions<StorageOptions> options)
{
    private const string BucketAlreadyOwnedByYou = "BucketAlreadyOwnedByYou";

    public async Task EnsureBucketAsync(CancellationToken cancellationToken)
    {
        StorageOptions storage = options.Value;
        long started = Stopwatch.GetTimestamp();

        while (true)
        {
            try
            {
                await EnsureBucketOnceAsync(storage.Bucket, cancellationToken).ConfigureAwait(false);

                return;
            }
            catch (ObjectStorageUnavailableException) when (Stopwatch.GetElapsedTime(started) + storage.BootstrapRetryInterval < storage.BootstrapTimeout)
            {
                await Task.Delay(storage.BootstrapRetryInterval, TimeProvider.System, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    public async Task PutAsync(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        PutObjectRequest request = new()
        {
            BucketName = options.Value.Bucket,
            Key = key,
            InputStream = content,
            ContentType = contentType,
        };

        _ = await GuardAsync(() => client.PutObjectAsync(request, cancellationToken), cancellationToken).ConfigureAwait(false);
    }

    public async Task<StoredObject?> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        try
        {
            GetObjectResponse response = await GuardAsync(() => client.GetObjectAsync(options.Value.Bucket, key, cancellationToken), cancellationToken).ConfigureAwait(false);

            return new StoredObject(response);
        }
        catch (ObjectStorageUnavailableException exception) when (exception.InnerException is NoSuchKeyException)
        {
            return null;
        }
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        _ = await GuardAsync(() => client.DeleteObjectAsync(options.Value.Bucket, key, cancellationToken), cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> CanReachBucketAsync(CancellationToken cancellationToken)
    {
        try
        {
            _ = await GuardAsync(() => client.GetBucketLocationAsync(options.Value.Bucket, cancellationToken), cancellationToken).ConfigureAwait(false);

            return true;
        }
        catch (ObjectStorageUnavailableException)
        {
            return false;
        }
    }

    private static bool IsStorageFailure(Exception exception, CancellationToken cancellationToken)
    {
        return exception switch
        {
            AmazonServiceException or AmazonClientException or HttpRequestException or IOException or TimeoutException => true,
            OperationCanceledException => !cancellationToken.IsCancellationRequested,
            _ => false,
        };
    }

    private static async Task<TResponse> GuardAsync<TResponse>(Func<Task<TResponse>> operation, CancellationToken cancellationToken)
    {
        try
        {
            return await operation().ConfigureAwait(false);
        }
        catch (Exception exception) when (IsStorageFailure(exception, cancellationToken))
        {
            throw new ObjectStorageUnavailableException("The object storage request failed.", exception);
        }
    }

    private async Task EnsureBucketOnceAsync(string bucket, CancellationToken cancellationToken)
    {
        try
        {
            _ = await GuardAsync(() => client.GetBucketLocationAsync(bucket, cancellationToken), cancellationToken).ConfigureAwait(false);
        }
        catch (ObjectStorageUnavailableException exception) when (exception.InnerException is AmazonS3Exception { StatusCode: HttpStatusCode.NotFound })
        {
            await CreateBucketAsync(bucket, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task CreateBucketAsync(string bucket, CancellationToken cancellationToken)
    {
        try
        {
            _ = await GuardAsync(() => client.PutBucketAsync(bucket, cancellationToken), cancellationToken).ConfigureAwait(false);
        }
        catch (ObjectStorageUnavailableException exception) when (exception.InnerException is AmazonS3Exception { ErrorCode: BucketAlreadyOwnedByYou })
        {
        }
    }
}