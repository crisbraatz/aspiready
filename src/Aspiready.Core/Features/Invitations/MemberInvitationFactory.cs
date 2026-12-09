using Aspiready.Core.Features.Organizations;

namespace Aspiready.Core.Features.Invitations;

public static class MemberInvitationFactory
{
    public static Invitation CreatePending(Guid organizationId, string email, MembershipRole role, string language, DateTimeOffset now, TimeSpan validity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(language);

        string trimmed = email.Trim();

        return new Invitation
        {
            Id = Guid.CreateVersion7(now),
            Kind = InvitationKind.Member,
            Email = trimmed,
            NormalizedEmail = trimmed.ToUpperInvariant(),
            OrganizationId = organizationId,
            OrganizationRole = role,
            State = InvitationState.Pending,
            Language = language,
            CreatedAt = now,
            ExpiresAt = now + validity,
        };
    }
}