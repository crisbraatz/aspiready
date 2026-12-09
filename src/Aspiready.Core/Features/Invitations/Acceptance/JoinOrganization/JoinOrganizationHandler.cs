using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Invitations.Acceptance.JoinOrganization;

public static class JoinOrganizationHandler
{
    public static async Task<JoinOrganizationResult> HandleAsync(
        JoinOrganizationCommand command,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset now = timeProvider.GetUtcNow();

        Invitation? invitation = await platform.Invitations
            .SingleOrDefaultAsync(candidate => candidate.Id == command.InvitationId, cancellationToken)
            .ConfigureAwait(false);

        JoinOrganizationResult? rejection = await DecideAsync(command, invitation, platform, now, cancellationToken).ConfigureAwait(false);

        if (rejection is not null)
        {
            return rejection;
        }

        Invitation accepted = invitation!;
        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);
        Membership? existing = await platform.Memberships
            .SingleOrDefaultAsync(membership => membership.AccountId == command.AccountId && membership.OrganizationId == accepted.OrganizationId, cancellationToken)
            .ConfigureAwait(false);

        if (accepted.Kind == InvitationKind.Member && existing is not null && existing.Status != MembershipStatus.Removed)
        {
            return JoinOrganizationResult.AlreadyMember;
        }

        bool restored = existing is not null;
        Grant(platform, existing, accepted, command.AccountId, now);

        accepted.State = InvitationState.Accepted;
        accepted.AcceptedAt = now;
        accepted.AcceptedByAccountId = command.AccountId;

        _ = platform.AuditEntries.Add(AuditEntries.ByAccount(AuditActions.InvitationAccepted, accepted.OrganizationId, accepted.Id, command.AccountId, clientAddressHash, now));
        string membershipAction = restored && accepted.Kind == InvitationKind.Member ? AuditActions.MembershipRestored : AuditActions.MembershipGranted;
        _ = platform.AuditEntries.Add(AuditEntries.ByAccount(membershipAction, accepted.OrganizationId, command.AccountId, command.AccountId, clientAddressHash, now));

        return new JoinOrganizationResult(JoinOrganizationOutcome.Joined, accepted.OrganizationId);
    }

    private static async Task<JoinOrganizationResult?> DecideAsync(JoinOrganizationCommand command, Invitation? invitation, PlatformDbContext platform, DateTimeOffset now, CancellationToken cancellationToken)
    {
        bool administratorExists = await platform.PlatformAdministrators.AnyAsync(cancellationToken).ConfigureAwait(false);
        bool matches = TokenHasher.AreEqual(invitation?.TokenHash, command.TokenHash);
        InvitationAccessOutcome access = InvitationAccess.Evaluate(matches ? invitation : null, administratorExists, now);

        if (access == InvitationAccessOutcome.Expired)
        {
            return JoinOrganizationResult.Expired;
        }

        if (access != InvitationAccessOutcome.Valid || invitation!.Kind == InvitationKind.Installer)
        {
            return JoinOrganizationResult.Invalid;
        }

        if (invitation.Kind == InvitationKind.Member && !await IsOrganizationActiveAsync(platform, invitation.OrganizationId, cancellationToken).ConfigureAwait(false))
        {
            return JoinOrganizationResult.Invalid;
        }

        string? accountEmail = await platform.Users
            .Where(account => account.Id == command.AccountId && account.Status == AccountStatus.Active)
            .Select(account => account.NormalizedEmail)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return string.Equals(accountEmail, invitation.NormalizedEmail, StringComparison.Ordinal) ? null : JoinOrganizationResult.WrongAccount;
    }

    private static Task<bool> IsOrganizationActiveAsync(PlatformDbContext platform, Guid organizationId, CancellationToken cancellationToken)
    {
        return platform.Organizations.AnyAsync(organization => organization.Id == organizationId && organization.Status == OrganizationStatus.Active, cancellationToken);
    }

    private static void Grant(PlatformDbContext platform, Membership? existing, Invitation invitation, Guid accountId, DateTimeOffset now)
    {
        if (existing is null)
        {
            _ = platform.Memberships.Add(new Membership
            {
                AccountId = accountId,
                OrganizationId = invitation.OrganizationId,
                Role = invitation.OrganizationRole,
                Status = MembershipStatus.Active,
                CreatedAt = now,
                JoinedAt = now,
            });

            return;
        }

        if (existing.Status == MembershipStatus.Removed)
        {
            existing.JoinedAt = now;
        }

        existing.Role = invitation.OrganizationRole;
        existing.Status = MembershipStatus.Active;
        existing.BlockedAt = null;
        existing.RemovedAt = null;
    }
}