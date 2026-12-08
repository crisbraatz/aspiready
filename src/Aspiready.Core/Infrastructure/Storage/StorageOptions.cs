namespace Aspiready.Core.Infrastructure.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public Uri? ServiceUrl { get; set; }

    public string AccessKey { get; set; } = string.Empty;

    public string SecretKey { get; set; } = string.Empty;

    public string Bucket { get; set; } = "aspiready";

    public TimeSpan BootstrapTimeout { get; set; } = TimeSpan.FromSeconds(60);

    public TimeSpan BootstrapRetryInterval { get; set; } = TimeSpan.FromSeconds(2);
}