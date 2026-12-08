using System.Collections.Concurrent;

using Amazon.Runtime;
using Amazon.S3;

using Aspiready.Core.Infrastructure.Storage;

using Microsoft.Extensions.Options;

namespace Aspiready.Tests.Infrastructure.Storage;

internal static class StorageTestSupport
{
    private static readonly ConcurrentBag<AmazonS3Client> Clients = [];

    public static async Task CreateBucketAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        ObjectStorage storage = Create(fixture);

        await storage.EnsureBucketAsync(cancellationToken).ConfigureAwait(false);
    }

    public static ObjectStorage Create(IntegrationFixture fixture, string? serviceUrl = null, string? bucket = null, TimeSpan? bootstrapTimeout = null)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        StorageOptions options = new()
        {
            ServiceUrl = new Uri(serviceUrl ?? fixture.StorageServiceUrl),
            AccessKey = IntegrationFixture.StorageAccessKey,
            SecretKey = IntegrationFixture.StorageSecretKey,
            Bucket = bucket ?? IntegrationFixture.StorageBucket,
            BootstrapTimeout = bootstrapTimeout ?? TimeSpan.FromSeconds(5),
            BootstrapRetryInterval = TimeSpan.FromMilliseconds(100),
        };

        AmazonS3Config configuration = new()
        {
            ServiceURL = options.ServiceUrl.ToString(),
            ForcePathStyle = true,
            AuthenticationRegion = "us-east-1",
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            Timeout = TimeSpan.FromSeconds(2),
            MaxErrorRetry = 0,
        };

        AmazonS3Client client = new(new BasicAWSCredentials(options.AccessKey, options.SecretKey), configuration);
        Clients.Add(client);

        return new ObjectStorage(client, Options.Create(options));
    }
}