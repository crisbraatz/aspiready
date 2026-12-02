using Aspiready.Core.Features.Organizations;

namespace Aspiready.Core.Features.Invitations;

public sealed class Invitation
{
    public Guid Id { get; set; }

    public InvitationKind Kind { get; set; }

    public string Email { get; set; } = string.Empty;

    public string NormalizedEmail { get; set; } = string.Empty;

    public Guid OrganizationId { get; set; }

    public bool GrantsPlatformAdministrator { get; set; }

    public MembershipRole OrganizationRole { get; set; }

    public InvitationState State { get; set; }

    public string? TokenHash { get; set; }

    public string Language { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? SentAt { get; set; }

    public DateTimeOffset? AcceptedAt { get; set; }

    public Guid? AcceptedByAccountId { get; set; }

    public uint Version { get; set; }
}