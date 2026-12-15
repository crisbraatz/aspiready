using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Deletion.DeleteAccount;

internal static class AccountErasure
{
    public static async Task DeleteCredentialsAndStateAsync(PlatformDbContext platform, Guid accountId, CancellationToken cancellationToken)
    {
        _ = await platform.UserPasskeys.Where(passkey => passkey.UserId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        _ = await platform.UserTokens.Where(token => token.UserId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        _ = await platform.UserLogins.Where(login => login.UserId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        _ = await platform.UserClaims.Where(claim => claim.UserId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        _ = await platform.TotpCodeUses.Where(use => use.AccountId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        _ = await platform.DeviceSessions.Where(session => session.AccountId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        _ = await platform.SignInChallenges.Where(challenge => challenge.AccountId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        _ = await platform.SensitiveOperationGrants.Where(grant => grant.AccountId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        _ = await platform.AccountRecoveries.Where(recovery => recovery.AccountId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        _ = await platform.AccountEmailChanges.Where(change => change.AccountId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        _ = await platform.PlatformAdministrators.Where(administrator => administrator.AccountId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

        _ = await platform.Invitations
            .Where(invitation => invitation.AcceptedByAccountId == accountId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(invitation => invitation.Email, string.Empty)
                    .SetProperty(invitation => invitation.NormalizedEmail, string.Empty),
                cancellationToken)
            .ConfigureAwait(false);
    }

    public static void Anonymize(Account account, DateTimeOffset now)
    {
        account.Name = string.Empty;
        account.Email = null;
        account.NormalizedEmail = null;
        account.EmailConfirmed = false;
        account.UserName = null;
        account.NormalizedUserName = null;
        account.PhoneNumber = null;
        account.PhoneNumberConfirmed = false;
        account.PasswordHash = null;
        account.TwoFactorEnabled = false;
        account.LockoutEnd = null;
        account.AccessFailedCount = 0;
        account.Language = string.Empty;
        account.Appearance = AccountAppearance.System;
        account.RecoveryKeyHash = null;
        account.RecoveryKeyCreatedAt = null;
        account.RecoveryKeyAcknowledgedAt = null;
        account.LastAccessAt = null;
        account.PhotoObjectId = null;
        account.PhotoContentType = null;
        account.ProfileVersion++;
        account.AdministrationVersion++;
        account.Status = AccountStatus.Deleted;
        account.DeletedAt = now;
        account.SecurityStamp = Guid.NewGuid().ToString("N");
        account.ConcurrencyStamp = Guid.NewGuid().ToString("N");
    }

    public static void Remove(Membership membership, DateTimeOffset now)
    {
        membership.Status = MembershipStatus.Removed;
        membership.BlockedAt = null;
        membership.RemovedAt = now;
    }
}