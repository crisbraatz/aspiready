namespace Aspiready.Core.Infrastructure.Health;

internal sealed record FileHealthStatus(string Status, DateTimeOffset TimestampUtc);