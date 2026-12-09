using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Platform.Organizations;

internal static class ResponsibleInvitations
{
    public static async Task<Dictionary<Guid, Invitation>> LoadLatestAsync(PlatformDbContext platform, Guid[] organizationIds, CancellationToken cancellationToken)
    {
        List<Invitation> invitations = await platform.Invitations
            .AsNoTracking()
            .Where(invitation => organizationIds.Contains(invitation.OrganizationId))
            .OrderByDescending(invitation => invitation.State == InvitationState.Pending)
            .ThenByDescending(invitation => invitation.CreatedAt)
            .ThenByDescending(invitation => invitation.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return invitations
            .GroupBy(invitation => invitation.OrganizationId)
            .ToDictionary(group => group.Key, group => group.First());
    }

    public static string? PendingEmail(Invitation? invitation, DateTimeOffset now)
    {
        return invitation is { State: InvitationState.Pending } pending && pending.ExpiresAt > now ? pending.Email : null;
    }

    public static bool IsManageable(OrganizationStatus status, Invitation? invitation)
    {
        return status == OrganizationStatus.NeedsConfiguration
            && invitation is { Kind: InvitationKind.Organization, State: not InvitationState.Accepted };
    }
}