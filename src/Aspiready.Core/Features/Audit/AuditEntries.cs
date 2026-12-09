namespace Aspiready.Core.Features.Audit;

public static class AuditEntries
{
    public static AuditEntry ByPlatform(string action, Guid subjectId, Guid actorAccountId, string clientAddressHash, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(clientAddressHash);

        return new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            ActorAccountId = actorAccountId,
            Action = action,
            SubjectId = subjectId,
            ClientAddressHash = clientAddressHash,
        };
    }

    public static AuditEntry ByAccount(string action, Guid organizationId, Guid subjectId, Guid actorAccountId, string clientAddressHash, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(clientAddressHash);

        return new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            ActorAccountId = actorAccountId,
            Action = action,
            OrganizationId = organizationId,
            SubjectId = subjectId,
            ClientAddressHash = clientAddressHash,
        };
    }
}