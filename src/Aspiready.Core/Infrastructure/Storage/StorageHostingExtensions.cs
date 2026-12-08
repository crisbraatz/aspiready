using Amazon.Runtime;
using Amazon.S3;

using Aspiready.Core.Infrastructure.Hosting;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Aspiready.Core.Infrastructure.Storage;

public static class StorageHostingExtensions
{
    private const string Region = "us-east-1";

    private const int MaxRetries = 2;

    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);

    public static TBuilder AddObjectStorage<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.Services.AddOptions<StorageOptions>()
            .Bind(builder.Configuration.GetSection(StorageOptions.SectionName))
            .Validate(options => options.ServiceUrl is { IsAbsoluteUri: true, Scheme: "http" or "https" }, "Storage__ServiceUrl must be an absolute http or https URL.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.AccessKey), "Storage__AccessKey is missing.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.SecretKey), "Storage__SecretKey is missing.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.Bucket), "Storage__Bucket is missing.")
            .Validate(options => options.BootstrapTimeout > TimeSpan.Zero && options.BootstrapRetryInterval > TimeSpan.Zero, "Storage__BootstrapTimeout and Storage__BootstrapRetryInterval must be greater than zero.")
            .ValidateOnStart();

        _ = builder.Services.AddSingleton<IAmazonS3>(serviceProvider =>
        {
            StorageOptions options = serviceProvider.GetRequiredService<IOptions<StorageOptions>>().Value;
            AmazonS3Config configuration = new()
            {
                ServiceURL = options.ServiceUrl!.ToString(),
                ForcePathStyle = true,
                AuthenticationRegion = Region,
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
                Timeout = RequestTimeout,
                MaxErrorRetry = MaxRetries,
            };

            return new AmazonS3Client(new BasicAWSCredentials(options.AccessKey, options.SecretKey), configuration);
        });
        _ = builder.Services.AddSingleton<ObjectStorage>();
        _ = builder.Services.AddHealthChecks()
            .AddCheck<StorageReadinessCheck>("storage", tags: [ReadinessHostingExtensions.ReadyTag]);

        return builder;
    }
}