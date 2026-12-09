using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Support;

internal static class MemberInvitationSeed
{
    public static async Task<SeededInvitation> AddAsync(IntegrationFixture fixture, Guid organizationId, string email, MembershipRole role = MembershipRole.Member, InvitationState state = InvitationState.Pending, TimeSpan? validity = null, string language = "en", bool sent = true)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        DateTimeOffset now = fixture.Time.GetStorableUtcNow();
        string token = InvitationToken.Generate();
        Invitation invitation = new()
        {
            Id = Guid.CreateVersion7(now),
            Kind = InvitationKind.Member,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            OrganizationId = organizationId,
            OrganizationRole = role,
            State = state,
            TokenHash = sent ? TokenHasher.Hash(token) : null,
            Language = language,
            CreatedAt = now,
            SentAt = sent ? now : null,
            ExpiresAt = now + (validity ?? TimeSpan.FromHours(24)),
        };

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.Invitations.Add(invitation);
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }

        return new SeededInvitation(invitation, token);
    }

    public static async Task<Invitation[]> ForOrganizationAsync(IntegrationFixture fixture, Guid organizationId, InvitationKind kind = InvitationKind.Member)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Invitations
                .AsNoTracking()
                .Where(invitation => invitation.OrganizationId == organizationId && invitation.Kind == kind)
                .OrderBy(invitation => invitation.CreatedAt)
                .ThenBy(invitation => invitation.Id)
                .ToArrayAsync(TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }
}