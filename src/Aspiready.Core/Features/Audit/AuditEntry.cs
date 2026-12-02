namespace Aspiready.Core.Features.Audit;

public sealed class AuditEntry
{
    public Guid Id { get; set; }

    public DateTimeOffset OccurredAt { get; set; }

    public Guid? ActorAccountId { get; set; }

    public string Action { get; set; } = string.Empty;

    public Guid? OrganizationId { get; set; }

    public Guid? SubjectId { get; set; }

    public string? ClientAddressHash { get; set; }
}