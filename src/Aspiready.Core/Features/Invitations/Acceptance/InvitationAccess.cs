using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Invitations.Acceptance;

public static class InvitationAccess
{
    public static InvitationAccessOutcome Evaluate(Invitation? invitation, bool administratorExists, DateTimeOffset now)
    {
        return invitation is null || (invitation.Kind == InvitationKind.Installer && administratorExists)
            ? InvitationAccessOutcome.Invalid
            : StateOutcome(invitation, now);
    }

    private static InvitationAccessOutcome StateOutcome(Invitation invitation, DateTimeOffset now)
    {
        return invitation.State switch
        {
            InvitationState.Pending => invitation.ExpiresAt > now ? InvitationAccessOutcome.Valid : InvitationAccessOutcome.Expired,
            InvitationState.Expired => InvitationAccessOutcome.Expired,
            InvitationState.Accepted or InvitationState.Revoked => InvitationAccessOutcome.Invalid,
            _ => InvitationAccessOutcome.Invalid,
        };
    }

    public static async Task<InvitationAccessResult> ToResultAsync(PlatformDbContext platform, Invitation? invitation, bool administratorExists, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(platform);

        InvitationAccessOutcome outcome = Evaluate(invitation, administratorExists, now);

        if (outcome == InvitationAccessOutcome.Expired)
        {
            return InvitationAccessResult.Expired;
        }

        if (outcome != InvitationAccessOutcome.Valid || invitation is null)
        {
            return InvitationAccessResult.Invalid;
        }

        if (invitation.Kind == InvitationKind.Installer)
        {
            return InvitationAccessResult.Valid(invitation);
        }

        Organization? organization = await platform.Organizations
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == invitation.OrganizationId, cancellationToken)
            .ConfigureAwait(false);

        if (invitation.Kind == InvitationKind.Member && organization?.Status != OrganizationStatus.Active)
        {
            return InvitationAccessResult.Invalid;
        }

        string? organizationName = organization?.Name;
        bool accountExists = await platform.Users
            .AnyAsync(account => account.NormalizedEmail == invitation.NormalizedEmail, cancellationToken)
            .ConfigureAwait(false);

        return InvitationAccessResult.Valid(invitation, organizationName, accountExists);
    }
}