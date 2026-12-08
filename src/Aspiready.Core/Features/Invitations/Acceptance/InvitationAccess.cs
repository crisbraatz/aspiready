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

        if (invitation.Kind != InvitationKind.Organization)
        {
            return InvitationAccessResult.Valid(invitation);
        }

        string? organizationName = await platform.Organizations
            .Where(organization => organization.Id == invitation.OrganizationId)
            .Select(organization => organization.Name)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        bool accountExists = await platform.Users
            .AnyAsync(account => account.NormalizedEmail == invitation.NormalizedEmail, cancellationToken)
            .ConfigureAwait(false);

        return InvitationAccessResult.Valid(invitation, organizationName, accountExists);
    }
}