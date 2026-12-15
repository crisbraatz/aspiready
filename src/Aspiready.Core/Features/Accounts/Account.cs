using Microsoft.AspNetCore.Identity;

namespace Aspiready.Core.Features.Accounts;

public sealed class Account : IdentityUser<Guid>
{
    public string Name { get; set; } = string.Empty;

    public string Language { get; set; } = string.Empty;

    public AccountStatus Status { get; set; }

    public string? RecoveryKeyHash { get; set; }

    public DateTimeOffset? RecoveryKeyCreatedAt { get; set; }

    public DateTimeOffset? RecoveryKeyAcknowledgedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? LastAccessAt { get; set; }

    public int AdministrationVersion { get; set; } = 1;

    public AccountAppearance Appearance { get; set; } = AccountAppearance.System;

    public Guid? PhotoObjectId { get; set; }

    public string? PhotoContentType { get; set; }

    public int ProfileVersion { get; set; } = 1;

    public DateTimeOffset? DeletedAt { get; set; }
}