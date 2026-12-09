using Aspiready.Core.Features.Organizations;

namespace Aspiready.Core.Features.Invitations.Acceptance;

public sealed record InvitationSummary(
    Guid InvitationId,
    string Email,
    DateTimeOffset ExpiresAt,
    string Language,
    InvitationKind Kind,
    Guid OrganizationId,
    string? OrganizationName,
    bool AccountExists,
    MembershipRole OrganizationRole);