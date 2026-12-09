using Aspiready.Core.Features.Invitations.Management;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Invitations.MemberInvitations;

internal static class MemberInvitationRules
{
    public static IQueryable<Invitation> Listed(IQueryable<Invitation> invitations, Guid organizationId)
    {
        return invitations.Where(invitation => invitation.OrganizationId == organizationId && invitation.Kind == InvitationKind.Member && invitation.State == InvitationState.Pending);
    }

    public static async Task<MemberInvitationOutcome?> CheckAccessAsync(PlatformDbContext platform, Guid accountId, Guid organizationId, CancellationToken cancellationToken)
    {
        OrganizationAdministration administration = await OrganizationAccess.ResolveForMemberAdministrationAsync(platform, accountId, organizationId, cancellationToken).ConfigureAwait(false);

        return ToOutcome(administration);
    }

    public static async Task<MemberInvitationOutcome?> CheckLockedAccessAsync(PlatformDbContext platform, Guid accountId, Guid organizationId, CancellationToken cancellationToken)
    {
        OrganizationAdministration administration = await OrganizationAccess.ResolveForLockedMemberAdministrationAsync(platform, accountId, organizationId, cancellationToken).ConfigureAwait(false);

        return ToOutcome(administration);
    }

    public static async Task<RecipientCheck> CheckRecipientAsync(PlatformDbContext platform, Guid organizationId, string normalizedEmail, Guid? replacedInvitationId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        bool alreadyMember = await platform.Memberships
            .Join(platform.Users, membership => membership.AccountId, account => account.Id, (membership, account) => new { membership.OrganizationId, membership.Status, account.NormalizedEmail })
            .AnyAsync(row => row.OrganizationId == organizationId && row.NormalizedEmail == normalizedEmail && (row.Status == MembershipStatus.Active || row.Status == MembershipStatus.Blocked), cancellationToken)
            .ConfigureAwait(false);

        if (alreadyMember)
        {
            return new RecipientCheck(MemberInvitationOutcome.AlreadyMember, Expired: null);
        }

        Invitation? pending = await Listed(platform.Invitations, organizationId)
            .Where(invitation => invitation.NormalizedEmail == normalizedEmail && invitation.Id != replacedInvitationId)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return pending is null
            ? new RecipientCheck(Rejection: null, Expired: null)
            : pending.ExpiresAt > now
            ? new RecipientCheck(MemberInvitationOutcome.AlreadyPending, Expired: null)
            : new RecipientCheck(Rejection: null, pending);
    }

    public static async Task<Invitation?> FindLockedAsync(PlatformDbContext platform, Guid organizationId, Guid invitationId, CancellationToken cancellationToken)
    {
        await InvitationRowLock.AcquireAsync(platform, organizationId, invitationId, cancellationToken).ConfigureAwait(false);

        return await platform.Invitations
            .SingleOrDefaultAsync(invitation => invitation.Id == invitationId && invitation.OrganizationId == organizationId && invitation.Kind == InvitationKind.Member, cancellationToken)
            .ConfigureAwait(false);
    }

    public static Invitation Replace(PlatformDbContext platform, Invitation previous, string email, DateTimeOffset now, TimeSpan validity)
    {
        OrganizationInvitationManagement.Revoke(previous);

        Invitation replacement = MemberInvitationFactory.CreatePending(previous.OrganizationId, email, previous.OrganizationRole, previous.Language, now, validity);

        _ = platform.Invitations.Add(replacement);

        return replacement;
    }

    private static MemberInvitationOutcome? ToOutcome(OrganizationAdministration administration)
    {
        return administration switch
        {
            OrganizationAdministration.Allowed => null,
            OrganizationAdministration.Forbidden => MemberInvitationOutcome.Forbidden,
            OrganizationAdministration.NotFound => MemberInvitationOutcome.OrganizationNotFound,
            _ => throw new ArgumentOutOfRangeException(nameof(administration), administration, "Unknown organization administration."),
        };
    }
}