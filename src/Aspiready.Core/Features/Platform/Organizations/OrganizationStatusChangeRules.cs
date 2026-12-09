using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Platform.Organizations.Notifications.SendOrganizationStatusNotificationEmail;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

using Wolverine;

namespace Aspiready.Core.Features.Platform.Organizations;

internal static class OrganizationStatusChangeRules
{
    public static async Task<(OrganizationStatusChangeResult, OutgoingMessages)> ApplyAsync(
        OrganizationStatusChangeRequest request,
        PlatformDbContext platform,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (!await PlatformAccess.ResolveForLockedChangeAsync(platform, request.AccountId, cancellationToken).ConfigureAwait(false))
        {
            return Rejected(OrganizationStatusChangeOutcome.Forbidden);
        }

        await OrganizationRowLock.AcquireAsync(platform, request.OrganizationId, cancellationToken).ConfigureAwait(false);

        Organization? organization = await platform.Organizations
            .SingleOrDefaultAsync(candidate => candidate.Id == request.OrganizationId, cancellationToken)
            .ConfigureAwait(false);

        if (organization is null)
        {
            return Rejected(OrganizationStatusChangeOutcome.NotFound);
        }

        OrganizationStatusChangeOutcome decision = Decide(request, organization);

        if (decision != OrganizationStatusChangeOutcome.Succeeded)
        {
            return Rejected(decision);
        }

        DateTimeOffset now = timeProvider.GetStorableUtcNow();
        string clientAddressHash = await addressHasher.HashAsync(request.ClientAddress, cancellationToken).ConfigureAwait(false);
        bool suspend = request.Change == OrganizationStatusChange.Suspend;
        OrganizationStatusNotificationKind kind = suspend ? OrganizationStatusNotificationKind.Suspended : OrganizationStatusNotificationKind.Reactivated;
        Guid[] recipients = await ActiveAdministratorsAsync(platform, request.OrganizationId, cancellationToken).ConfigureAwait(false);

        string action = suspend ? AuditActions.OrganizationSuspended : AuditActions.OrganizationReactivated;

        organization.Status = suspend ? OrganizationStatus.Suspended : OrganizationStatus.Active;

        _ = platform.AuditEntries.Add(AuditEntries.ByAccount(action, organizationId: organization.Id, subjectId: organization.Id, request.AccountId, clientAddressHash, now));

        OutgoingMessages notices = [];
        notices.AddRange(recipients.Select(accountId => new SendOrganizationStatusNotificationEmailCommand(accountId, organization.Id, kind, now)));

        return (new OrganizationStatusChangeResult(OrganizationStatusChangeOutcome.Succeeded), notices);
    }

    private static (OrganizationStatusChangeResult, OutgoingMessages) Rejected(OrganizationStatusChangeOutcome outcome)
    {
        return (new OrganizationStatusChangeResult(outcome), []);
    }

    private static OrganizationStatusChangeOutcome Decide(OrganizationStatusChangeRequest request, Organization organization)
    {
        return request.ExpectedVersion != organization.Version
            ? OrganizationStatusChangeOutcome.VersionMismatch
            : StatusRefusal(request.Change, organization.Status) ?? OrganizationStatusChangeOutcome.Succeeded;
    }

    private static OrganizationStatusChangeOutcome? StatusRefusal(OrganizationStatusChange change, OrganizationStatus status)
    {
        return change switch
        {
            OrganizationStatusChange.Suspend when status != OrganizationStatus.Active => OrganizationStatusChangeOutcome.NotActive,
            OrganizationStatusChange.Reactivate when status != OrganizationStatus.Suspended => OrganizationStatusChangeOutcome.NotSuspended,
            _ => null,
        };
    }

    private static async Task<Guid[]> ActiveAdministratorsAsync(PlatformDbContext platform, Guid organizationId, CancellationToken cancellationToken)
    {
        return await platform.Memberships
            .AsNoTracking()
            .Where(membership => membership.OrganizationId == organizationId
                && membership.Role == MembershipRole.Administrator
                && membership.Status == MembershipStatus.Active
                && platform.Users.Any(account => account.Id == membership.AccountId && account.Status == AccountStatus.Active))
            .OrderBy(membership => membership.AccountId)
            .Select(membership => membership.AccountId)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}