using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.Deletion.SendAccountDeletedEmail;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Accounts.Profile.Photo;
using Aspiready.Core.Features.Accounts.Profile.Photo.DeletePhotoObject;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Organizations.Members.Notifications.SendMembershipNotificationEmail;
using Aspiready.Core.Features.Platform;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

using Wolverine;

namespace Aspiready.Core.Features.Accounts.Deletion.DeleteAccount;

public static class DeleteAccountHandler
{
    public static async Task<(DeleteAccountResult, OutgoingMessages)> HandleAsync(
        DeleteAccountCommand command,
        PlatformDbContext platform,
        ILookupNormalizer normalizer,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(normalizer);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        string typedEmail = normalizer.NormalizeEmail(command.Email) ?? throw new ArgumentException("The e-mail is required.", nameof(command));
        DateTimeOffset now = timeProvider.GetStorableUtcNow();

        (Account? account, List<Membership> memberships) = await LockAndLoadAsync(platform, command.AccountId, cancellationToken).ConfigureAwait(false);

        if (account is null)
        {
            return Refused(DeleteAccountOutcome.AccountNotFound);
        }

        DeleteAccountResult? refusal = await DecideAsync(command, platform, account, typedEmail, now, cancellationToken).ConfigureAwait(false);

        if (refusal is not null)
        {
            return (refusal, []);
        }

        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);
        OutgoingMessages messages = await ErasureMessagesAsync(platform, account, memberships, now, cancellationToken).ConfigureAwait(false);

        foreach (Membership membership in memberships)
        {
            AccountErasure.Remove(membership, now);
            _ = platform.AuditEntries.Add(AuditEntries.ByAccount(AuditActions.MembershipRemoved, membership.OrganizationId, account.Id, account.Id, clientAddressHash, now));
        }

        await AccountErasure.DeleteCredentialsAndStateAsync(platform, account.Id, cancellationToken).ConfigureAwait(false);

        AccountErasure.Anonymize(account, now);

        _ = platform.AuditEntries.Add(AuditEntries.ByPlatform(AuditActions.AccountDeleted, account.Id, account.Id, clientAddressHash, now));

        return (DeleteAccountResult.Deleted, messages);
    }

    private static async Task<(Account? Account, List<Membership> Memberships)> LockAndLoadAsync(PlatformDbContext platform, Guid accountId, CancellationToken cancellationToken)
    {
        Guid[] organizationIds = await OrganizationsOfAsync(platform, accountId, cancellationToken).ConfigureAwait(false);

        await PlatformAdministratorLock.AcquireAsync(platform, cancellationToken).ConfigureAwait(false);
        await LockOrganizationsAsync(platform, organizationIds, cancellationToken).ConfigureAwait(false);
        await AccountRowLock.AcquireAsync(platform, accountId, cancellationToken).ConfigureAwait(false);

        Account? account = await platform.Users
            .SingleOrDefaultAsync(candidate => candidate.Id == accountId && candidate.Status == AccountStatus.Active, cancellationToken)
            .ConfigureAwait(false);

        List<Membership> memberships = await platform.Memberships
            .Where(membership => membership.AccountId == accountId && membership.Status != MembershipStatus.Removed)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        await LockOrganizationsAsync(platform, [.. memberships.Select(membership => membership.OrganizationId).Except(organizationIds)], cancellationToken).ConfigureAwait(false);

        return (account, memberships);
    }

    private static async Task<DeleteAccountResult?> DecideAsync(DeleteAccountCommand command, PlatformDbContext platform, Account account, string typedEmail, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!string.Equals(account.NormalizedEmail, typedEmail, StringComparison.Ordinal))
        {
            return DeleteAccountResult.Refused(DeleteAccountOutcome.EmailMismatch);
        }

        IReadOnlyList<AccountDeletionBlocker> blockers = await AccountDeletionBlockers.FindAsync(platform, account.Id, cancellationToken).ConfigureAwait(false);

        if (blockers.Count > 0)
        {
            return DeleteAccountResult.BlockedBy(blockers);
        }

        GrantRequirement requirement = GrantRequirement.ForAccount(account.Id, SensitiveOperations.AccountDelete);
        bool consumed = await SensitiveOperationGrantConsumer.ConsumeAsync(platform, requirement, command.GrantId, now, cancellationToken).ConfigureAwait(false);

        return consumed ? null : DeleteAccountResult.Refused(DeleteAccountOutcome.GrantInvalid);
    }

    private static (DeleteAccountResult, OutgoingMessages) Refused(DeleteAccountOutcome outcome)
    {
        return (DeleteAccountResult.Refused(outcome), []);
    }

    private static async Task<Guid[]> OrganizationsOfAsync(PlatformDbContext platform, Guid accountId, CancellationToken cancellationToken)
    {
        return await platform.Memberships
            .AsNoTracking()
            .Where(membership => membership.AccountId == accountId && membership.Status != MembershipStatus.Removed)
            .Select(membership => membership.OrganizationId)
            .OrderBy(organizationId => organizationId)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task LockOrganizationsAsync(PlatformDbContext platform, Guid[] organizationIds, CancellationToken cancellationToken)
    {
        foreach (Guid organizationId in organizationIds.Order())
        {
            await MembershipLock.AcquireAsync(platform, organizationId, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<OutgoingMessages> ErasureMessagesAsync(PlatformDbContext platform, Account account, List<Membership> memberships, DateTimeOffset now, CancellationToken cancellationToken)
    {
        Guid[] organizationIds = [.. memberships.Select(membership => membership.OrganizationId)];

        var recipients = await platform.Memberships
            .AsNoTracking()
            .Where(membership => organizationIds.Contains(membership.OrganizationId)
                && membership.AccountId != account.Id
                && membership.Role == MembershipRole.Administrator
                && membership.Status == MembershipStatus.Active
                && platform.Users.Any(candidate => candidate.Id == membership.AccountId && candidate.Status == AccountStatus.Active))
            .Select(membership => new { membership.OrganizationId, membership.AccountId })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        OutgoingMessages messages = [new SendAccountDeletedEmailCommand(account.Id, account.Email!, account.Language, now)];

        if (account.PhotoObjectId is { } photoObjectId)
        {
            messages.Add(new DeletePhotoObjectCommand(AccountPhoto.ObjectKey(account.Id, photoObjectId)));
        }

        messages.AddRange(recipients.Select(recipient => new SendMembershipNotificationEmailCommand(recipient.AccountId, recipient.OrganizationId, MembershipNotificationKind.MemberAccountDeleted, MembershipRole.Administrator, now)));

        return messages;
    }
}