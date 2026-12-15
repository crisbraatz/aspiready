using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Platform.Accounts.Notifications.SendAccountAdministrationNotificationEmail;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Platform.Accounts;

internal static class PlatformAccountChangeRules
{
    public static async Task<(PlatformAccountChangeResult, SendAccountAdministrationNotificationEmailCommand?)> ApplyAsync(
        PlatformAccountChangeRequest request,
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
            return Rejected(PlatformAccountChangeOutcome.Forbidden);
        }

        await AccountRowLock.AcquireAsync(platform, request.TargetAccountId, cancellationToken).ConfigureAwait(false);

        DateTimeOffset now = timeProvider.GetStorableUtcNow();
        PlatformAccountChangeFacts facts = await ReadFactsAsync(request, platform, now, cancellationToken).ConfigureAwait(false);
        PlatformAccountChangeOutcome decision = PlatformAccountChangeDecision.Decide(facts);

        if (decision != PlatformAccountChangeOutcome.Succeeded)
        {
            return Rejected(decision);
        }

        if (PlatformAccountChangeDecision.NeedsGrant(request.Change) && !await ConsumeGrantAsync(request, platform, now, cancellationToken).ConfigureAwait(false))
        {
            return Rejected(PlatformAccountChangeOutcome.GrantInvalid);
        }

        string clientAddressHash = await addressHasher.HashAsync(request.ClientAddress, cancellationToken).ConfigureAwait(false);
        (string action, AccountAdministrationNotificationKind kind) = await MutateAsync(request, platform, now, cancellationToken).ConfigureAwait(false);

        _ = platform.AuditEntries.Add(AuditEntries.ByPlatform(action, request.TargetAccountId, request.AccountId, clientAddressHash, now));

        return (PlatformAccountChangeResult.Succeeded, new SendAccountAdministrationNotificationEmailCommand(request.TargetAccountId, kind, now));
    }

    private static (PlatformAccountChangeResult, SendAccountAdministrationNotificationEmailCommand?) Rejected(PlatformAccountChangeOutcome outcome)
    {
        return (new PlatformAccountChangeResult(outcome), null);
    }

    private static async Task<PlatformAccountChangeFacts> ReadFactsAsync(PlatformAccountChangeRequest request, PlatformDbContext platform, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var target = await platform.Users
            .AsNoTracking()
            .Where(account => account.Id == request.TargetAccountId)
            .Select(account => new
            {
                account.Status,
                account.AdministrationVersion,
                IsAdministrator = platform.PlatformAdministrators.Any(administrator => administrator.AccountId == account.Id),
            })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        Guid grantId = request.GrantId ?? Guid.Empty;
        bool grantProvided = grantId != Guid.Empty;

        if (target is null or { Status: AccountStatus.Deleted })
        {
            return PlatformAccountChangeFacts.NotFound(request.Change, grantProvided);
        }

        bool otherActiveAdministratorExists = await platform.PlatformAdministrators
            .AnyAsync(
                administrator => administrator.AccountId != request.TargetAccountId
                    && platform.Users.Any(account => account.Id == administrator.AccountId && account.Status == AccountStatus.Active),
                cancellationToken)
            .ConfigureAwait(false);

        bool grantUsable = grantProvided
            && PlatformAccountChangeDecision.NeedsGrant(request.Change)
            && await SensitiveOperationGrantConsumer.IsUsableAsync(platform, GrantRequirementFor(request), grantId, now, cancellationToken).ConfigureAwait(false);

        return new PlatformAccountChangeFacts(
            request.Change,
            grantProvided,
            TargetFound: true,
            VersionCurrent: request.ExpectedVersion == target.AdministrationVersion,
            StatusFits: StatusFits(request.Change, target.Status, target.IsAdministrator),
            IsSelf: request.TargetAccountId == request.AccountId,
            TargetIsActiveAdministrator: target.IsAdministrator && target.Status == AccountStatus.Active,
            otherActiveAdministratorExists,
            grantUsable);
    }

    private static bool StatusFits(PlatformAccountChange change, AccountStatus status, bool isAdministrator)
    {
        return change switch
        {
            PlatformAccountChange.Block => status == AccountStatus.Active,
            PlatformAccountChange.Unblock => status == AccountStatus.Blocked,
            PlatformAccountChange.GrantAdministrator => status == AccountStatus.Active && !isAdministrator,
            PlatformAccountChange.RevokeAdministrator => isAdministrator,
            _ => throw new ArgumentOutOfRangeException(nameof(change), change, "Unknown platform account change."),
        };
    }

    private static GrantRequirement GrantRequirementFor(PlatformAccountChangeRequest request)
    {
        string action = request.Change == PlatformAccountChange.GrantAdministrator ? SensitiveOperations.PlatformAdministratorGrant : SensitiveOperations.PlatformAdministratorRevoke;

        return GrantRequirement.ForTarget(request.AccountId, action, request.TargetAccountId);
    }

    private static async Task<bool> ConsumeGrantAsync(PlatformAccountChangeRequest request, PlatformDbContext platform, DateTimeOffset now, CancellationToken cancellationToken)
    {
        return await SensitiveOperationGrantConsumer.ConsumeAsync(platform, GrantRequirementFor(request), request.GrantId ?? Guid.Empty, now, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(string Action, AccountAdministrationNotificationKind Kind)> MutateAsync(PlatformAccountChangeRequest request, PlatformDbContext platform, DateTimeOffset now, CancellationToken cancellationToken)
    {
        switch (request.Change)
        {
            case PlatformAccountChange.Block:
                await AccountSessionsEnder.EndAllAsync(platform, request.TargetAccountId, cancellationToken).ConfigureAwait(false);
                await SetStatusAsync(platform, request.TargetAccountId, AccountStatus.Blocked, cancellationToken).ConfigureAwait(false);

                return (AuditActions.AccountBlocked, AccountAdministrationNotificationKind.Blocked);
            case PlatformAccountChange.Unblock:
                await AccountSessionsEnder.EndAllAsync(platform, request.TargetAccountId, cancellationToken).ConfigureAwait(false);
                await SetStatusAsync(platform, request.TargetAccountId, AccountStatus.Active, cancellationToken).ConfigureAwait(false);

                return (AuditActions.AccountUnblocked, AccountAdministrationNotificationKind.Unblocked);
            case PlatformAccountChange.GrantAdministrator:
                _ = platform.PlatformAdministrators.Add(new PlatformAdministrator { AccountId = request.TargetAccountId, GrantedAt = now });
                await IncrementVersionAsync(platform, request.TargetAccountId, cancellationToken).ConfigureAwait(false);

                return (AuditActions.PlatformAdministratorGranted, AccountAdministrationNotificationKind.PlatformAdministratorGranted);
            case PlatformAccountChange.RevokeAdministrator:
                _ = await platform.PlatformAdministrators.Where(administrator => administrator.AccountId == request.TargetAccountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                await IncrementVersionAsync(platform, request.TargetAccountId, cancellationToken).ConfigureAwait(false);

                return (AuditActions.PlatformAdministratorRevoked, AccountAdministrationNotificationKind.PlatformAdministratorRevoked);
            default:
                throw new ArgumentOutOfRangeException(nameof(request), request.Change, "Unknown platform account change.");
        }
    }

    private static async Task SetStatusAsync(PlatformDbContext platform, Guid accountId, AccountStatus status, CancellationToken cancellationToken)
    {
        _ = await platform.Users
            .Where(account => account.Id == accountId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.Status, status)
                    .SetProperty(account => account.AdministrationVersion, account => account.AdministrationVersion + 1),
                cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task IncrementVersionAsync(PlatformDbContext platform, Guid accountId, CancellationToken cancellationToken)
    {
        _ = await platform.Users
            .Where(account => account.Id == accountId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.AdministrationVersion, account => account.AdministrationVersion + 1), cancellationToken)
            .ConfigureAwait(false);
    }
}