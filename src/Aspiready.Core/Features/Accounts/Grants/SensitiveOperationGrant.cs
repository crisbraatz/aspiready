namespace Aspiready.Core.Features.Accounts.Grants;

public sealed class SensitiveOperationGrant
{
    public const int MaxFailedAttempts = 5;

    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    public Guid Id { get; set; }

    public Guid AccountId { get; set; }

    public string Action { get; set; } = string.Empty;

    public string? ResourceId { get; set; }

    public Guid? OrganizationId { get; set; }

    public GrantState State { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? ConsumedAt { get; set; }

    public int FailedAttempts { get; set; }
}