namespace Aspiready.Core.Features.Organizations.Activity;

public sealed class OrganizationActivity
{
    public Guid Id { get; set; }

    public DateTimeOffset OccurredAt { get; set; }

    public Guid ActorAccountId { get; set; }

    public string Action { get; set; } = string.Empty;

    public Guid SubjectId { get; set; }
}