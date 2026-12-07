using Microsoft.Extensions.Configuration;

namespace Aspiready.Core.Features.Platform.Support;

public sealed class SupportOptions
{
    public const string SectionName = "Support";

    public const int MessageMaxLength = 500;

    public const int EmailMaxLength = 254;

    public string? Email { get; set; }

    [ConfigurationKeyName("Url")]
    public string? Link { get; set; }

    public IDictionary<string, string> Message { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
}