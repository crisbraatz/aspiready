using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Organizations.Members.Notifications.SendMembershipNotificationEmail;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Organizations.Members;

internal static class MembershipChangeRules
{
    public static async Task<(MembershipChangeResult, SendMembershipNotificationEmailCommand?)> ApplyAsync(
        MembershipChangeRequest request,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        OrganizationAdministration administration = await OrganizationAccess.ResolveForLockedMemberAdministrationAsync(platform, request.AccountId, request.OrganizationId, cancellationToken).ConfigureAwait(false);

        if (administration != OrganizationAdministration.Allowed)
        {
            return Rejected(administration == OrganizationAdministration.Forbidden ? MembershipChangeOutcome.Forbidden : MembershipChangeOutcome.OrganizationNotFound);
        }

        Membership? target = await platform.Memberships
            .SingleOrDefaultAsync(membership => membership.OrganizationId == request.OrganizationId && membership.AccountId == request.MemberAccountId && membership.Status != MembershipStatus.Removed, cancellationToken)
            .ConfigureAwait(false);

        if (target is null)
        {
            return Rejected(MembershipChangeOutcome.MembershipNotFound);
        }

        if (IsStale(request, target))
        {
            return Rejected(MembershipChangeOutcome.VersionMismatch);
        }

        if (request.MemberAccountId == request.AccountId)
        {
            return Rejected(MembershipChangeOutcome.Self);
        }

        if (LosesAdministrator(request, target) && !await HasOtherActiveAdministratorAsync(platform, request, cancellationToken).ConfigureAwait(false))
        {
            return Rejected(MembershipChangeOutcome.LastAdministrator);
        }

        if (request.Change == MembershipChange.ChangeRole && target.Role == request.NewRole)
        {
            return (MembershipChangeResult.Succeeded, null);
        }

        DateTimeOffset now = timeProvider.GetStorableUtcNow();
        string clientAddressHash = await addressHasher.HashAsync(request.ClientAddress, cancellationToken).ConfigureAwait(false);

        (string action, MembershipNotificationKind kind) = Mutate(request, target, now);

        _ = platform.AuditEntries.Add(AuditEntries.ByAccount(action, request.OrganizationId, target.AccountId, request.AccountId, clientAddressHash, now));

        return (MembershipChangeResult.Succeeded, new SendMembershipNotificationEmailCommand(target.AccountId, request.OrganizationId, kind, target.Role, now));
    }

    private static (MembershipChangeResult, SendMembershipNotificationEmailCommand?) Rejected(MembershipChangeOutcome outcome)
    {
        return (new MembershipChangeResult(outcome), null);
    }

    private static bool IsStale(MembershipChangeRequest request, Membership target)
    {
        bool statusFits = request.Change switch
        {
            MembershipChange.ChangeRole or MembershipChange.Remove => target.Status is MembershipStatus.Active or MembershipStatus.Blocked,
            MembershipChange.Block => target.Status == MembershipStatus.Active,
            MembershipChange.Unblock => target.Status == MembershipStatus.Blocked,
            _ => false,
        };

        return !statusFits || request.ExpectedVersion != target.Version;
    }

    private static bool LosesAdministrator(MembershipChangeRequest request, Membership target)
    {
        bool isActiveAdministrator = target is { Status: MembershipStatus.Active, Role: MembershipRole.Administrator };

        bool demotes = request.Change == MembershipChange.ChangeRole && request.NewRole == MembershipRole.Member;
        bool leaves = request.Change is MembershipChange.Block or MembershipChange.Remove;

        return isActiveAdministrator && (demotes || leaves);
    }

    private static async Task<bool> HasOtherActiveAdministratorAsync(PlatformDbContext platform, MembershipChangeRequest request, CancellationToken cancellationToken)
    {
        return await platform.Memberships
            .AnyAsync(
                membership => membership.OrganizationId == request.OrganizationId
                    && membership.AccountId != request.MemberAccountId
                    && membership.Role == MembershipRole.Administrator
                    && membership.Status == MembershipStatus.Active
                    && platform.Users.Any(account => account.Id == membership.AccountId && account.Status == AccountStatus.Active),
                cancellationToken)
            .ConfigureAwait(false);
    }

    private static (string Action, MembershipNotificationKind Kind) Mutate(MembershipChangeRequest request, Membership target, DateTimeOffset now)
    {
        switch (request.Change)
        {
            case MembershipChange.ChangeRole:
                target.Role = request.NewRole!.Value;

                return (AuditActions.MembershipRoleChanged, MembershipNotificationKind.RoleChanged);
            case MembershipChange.Block:
                target.Status = MembershipStatus.Blocked;
                target.BlockedAt = now;

                return (AuditActions.MembershipBlocked, MembershipNotificationKind.Blocked);
            case MembershipChange.Unblock:
                target.Status = MembershipStatus.Active;
                target.BlockedAt = null;

                return (AuditActions.MembershipUnblocked, MembershipNotificationKind.Unblocked);
            case MembershipChange.Remove:
                target.Status = MembershipStatus.Removed;
                target.BlockedAt = null;
                target.RemovedAt = now;

                return (AuditActions.MembershipRemoved, MembershipNotificationKind.Removed);
            default:
                throw new ArgumentOutOfRangeException(nameof(request), request.Change, "Unknown membership change.");
        }
    }
}