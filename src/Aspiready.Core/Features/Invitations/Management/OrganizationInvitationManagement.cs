using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Platform;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Invitations.Management;

public static class OrganizationInvitationManagement
{
    public static async Task<OrganizationInvitationDecision> DecideAsync(PlatformDbContext platform, Guid accountId, Guid organizationId, bool requiresPending, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);

        if (!await PlatformAccess.IsActiveAdministratorAsync(platform, accountId, cancellationToken).ConfigureAwait(false))
        {
            return Rejected(InvitationManagementOutcome.NotPlatformAdministrator);
        }

        OrganizationStatus? status = await platform.Organizations
            .Where(organization => organization.Id == organizationId)
            .Select(organization => (OrganizationStatus?)organization.Status)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (status is null)
        {
            return Rejected(InvitationManagementOutcome.OrganizationNotFound);
        }

        Invitation? latest = await platform.Invitations
            .Where(invitation => invitation.OrganizationId == organizationId && invitation.Kind == InvitationKind.Organization)
            .OrderByDescending(invitation => invitation.State == InvitationState.Pending)
            .ThenByDescending(invitation => invitation.CreatedAt)
            .ThenByDescending(invitation => invitation.Id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        bool manageable = status == OrganizationStatus.NeedsConfiguration
            && latest is not null
            && latest.State != InvitationState.Accepted
            && (!requiresPending || latest.State == InvitationState.Pending);

        if (!manageable)
        {
            return Rejected(InvitationManagementOutcome.NotPending);
        }

        bool databaseReady = await platform.DatabaseLocations
            .AnyAsync(location => location.OrganizationId == organizationId && location.LastMigratedAt != null, cancellationToken)
            .ConfigureAwait(false);

        return new OrganizationInvitationDecision(InvitationManagementOutcome.Succeeded, latest, databaseReady);
    }

    public static Invitation Replace(PlatformDbContext platform, Invitation latest, string email, string language, DateTimeOffset now, TimeSpan validity)
    {
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(latest);

        Revoke(latest);

        Invitation replacement = OrganizationInvitationFactory.CreatePending(latest.OrganizationId, email, language, now, validity);

        _ = platform.Invitations.Add(replacement);

        return replacement;
    }

    public static void Revoke(Invitation invitation)
    {
        ArgumentNullException.ThrowIfNull(invitation);

        if (invitation.State == InvitationState.Pending)
        {
            invitation.State = InvitationState.Revoked;
        }
    }

    private static OrganizationInvitationDecision Rejected(InvitationManagementOutcome outcome)
    {
        return new OrganizationInvitationDecision(outcome, Latest: null, DatabaseReady: false);
    }
}