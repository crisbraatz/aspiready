namespace Aspiready.Api.Infrastructure.DataProtection;

internal sealed class DataProtectionOptions
{
    public const string SectionName = "DataProtection";

    public string KeyEncryptionKey { get; set; } = string.Empty;

    public string PreviousKeyEncryptionKeys { get; set; } = string.Empty;
}