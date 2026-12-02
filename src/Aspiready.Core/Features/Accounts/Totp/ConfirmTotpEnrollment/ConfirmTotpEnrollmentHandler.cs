using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Accounts.Notifications.SendSecurityNotificationEmail;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Identity;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Totp.ConfirmTotpEnrollment;

public static class ConfirmTotpEnrollmentHandler
{
    public static async Task<(ConfirmTotpEnrollmentResult, SendSecurityNotificationEmailCommand?)> HandleAsync(
        ConfirmTotpEnrollmentCommand command,
        PlatformDbContext platform,
        UserManager<Account> userManager,
        IUserAuthenticationTokenStore<Account> tokenStore,
        TotpCodeVerifier verifier,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(userManager);
        ArgumentNullException.ThrowIfNull(tokenStore);
        ArgumentNullException.ThrowIfNull(verifier);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset now = timeProvider.GetUtcNow();

        Account? account = await platform.Users
            .SingleOrDefaultAsync(candidate => candidate.Id == command.AccountId, cancellationToken)
            .ConfigureAwait(false);

        if (account is not { Status: AccountStatus.Active })
        {
            return (ConfirmTotpEnrollmentResult.GrantInvalid, null);
        }

        if (account.TwoFactorEnabled)
        {
            return (ConfirmTotpEnrollmentResult.AlreadyEnabled, null);
        }

        GrantRequirement requirement = GrantRequirement.ForAccount(account.Id, SensitiveOperations.TotpEnable);

        if (!await SensitiveOperationGrantConsumer.IsUsableAsync(platform, requirement, command.GrantId, now, cancellationToken).ConfigureAwait(false))
        {
            await DiscardPendingKeyOfExpiredGrantAsync(command, platform, tokenStore, account, now, cancellationToken).ConfigureAwait(false);

            return (ConfirmTotpEnrollmentResult.GrantInvalid, null);
        }

        TotpVerificationResult verification = await verifier.VerifyAsync(account, command.Code, now, cancellationToken).ConfigureAwait(false);

        if (verification != TotpVerificationResult.Valid)
        {
            return (verification == TotpVerificationResult.Malformed ? ConfirmTotpEnrollmentResult.CodeMalformed : ConfirmTotpEnrollmentResult.CodeInvalid, null);
        }

        if (!await SensitiveOperationGrantConsumer.ConsumeAsync(platform, requirement, command.GrantId, now, cancellationToken).ConfigureAwait(false))
        {
            return (ConfirmTotpEnrollmentResult.GrantInvalid, null);
        }

        await EnableAsync(platform, userManager, addressHasher, account, command.ClientAddress, now, cancellationToken).ConfigureAwait(false);

        return (ConfirmTotpEnrollmentResult.Enabled, new SendSecurityNotificationEmailCommand(account.Id, SecurityNotificationKind.TotpEnabled, now));
    }

    private static async Task EnableAsync(
        PlatformDbContext platform,
        UserManager<Account> userManager,
        ClientAddressHasher addressHasher,
        Account account,
        string? clientAddress,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        IdentityResult enabled = await userManager.SetTwoFactorEnabledAsync(account, enabled: true).ConfigureAwait(false);

        if (!enabled.Succeeded)
        {
            throw new InvalidOperationException("TOTP could not be enabled.");
        }

        string clientAddressHash = await addressHasher.HashAsync(clientAddress, cancellationToken).ConfigureAwait(false);

        _ = platform.AuditEntries.Add(new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            ActorAccountId = account.Id,
            Action = AuditActions.TotpEnabled,
            SubjectId = account.Id,
            ClientAddressHash = clientAddressHash,
        });
    }

    private static async Task DiscardPendingKeyOfExpiredGrantAsync(
        ConfirmTotpEnrollmentCommand command,
        PlatformDbContext platform,
        IUserAuthenticationTokenStore<Account> tokenStore,
        Account account,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        bool expired = await platform.SensitiveOperationGrants
            .AnyAsync(
                grant => grant.Id == command.GrantId
                    && grant.AccountId == account.Id
                    && grant.Action == SensitiveOperations.TotpEnable
                    && grant.ExpiresAt <= now,
                cancellationToken)
            .ConfigureAwait(false);

        if (!expired)
        {
            return;
        }

        await tokenStore
            .RemoveTokenAsync(account, PlatformUserStore.AuthenticatorKeyLoginProvider, PlatformUserStore.AuthenticatorKeyName, cancellationToken)
            .ConfigureAwait(false);
    }
}