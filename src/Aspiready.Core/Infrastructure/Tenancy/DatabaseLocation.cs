namespace Aspiready.Core.Infrastructure.Tenancy;

public sealed class DatabaseLocation
{
    public Guid OrganizationId { get; set; }

    public string DatabaseName { get; set; } = string.Empty;

    public string SchemaVersion { get; set; } = string.Empty;

    public DateTimeOffset? LastMigratedAt { get; set; }

    public string? LastFailure { get; set; }
}