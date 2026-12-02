using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Accounts.Notifications.SendSecurityNotificationEmail;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Identity;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Totp.DisableTotp;

public static class DisableTotpHandler
{
    public static async Task<(DisableTotpOutcome, SendSecurityNotificationEmailCommand?)> HandleAsync(
        DisableTotpCommand command,
        PlatformDbContext platform,
        UserManager<Account> userManager,
        IUserAuthenticationTokenStore<Account> tokenStore,
        ClientAddressHasher addressHasher,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(userManager);
        ArgumentNullException.ThrowIfNull(tokenStore);
        ArgumentNullException.ThrowIfNull(addressHasher);
        ArgumentNullException.ThrowIfNull(timeProvider);

        DateTimeOffset now = timeProvider.GetUtcNow();

        Account? account = await platform.Users
            .SingleOrDefaultAsync(candidate => candidate.Id == command.AccountId, cancellationToken)
            .ConfigureAwait(false);

        if (account is not { Status: AccountStatus.Active })
        {
            return (DisableTotpOutcome.GrantInvalid, null);
        }

        if (!account.TwoFactorEnabled)
        {
            return (DisableTotpOutcome.NotEnabled, null);
        }

        GrantRequirement requirement = GrantRequirement.ForAccount(account.Id, SensitiveOperations.TotpDisable);

        if (!await SensitiveOperationGrantConsumer.ConsumeAsync(platform, requirement, command.GrantId, now, cancellationToken).ConfigureAwait(false))
        {
            return (DisableTotpOutcome.GrantInvalid, null);
        }

        await tokenStore
            .RemoveTokenAsync(account, PlatformUserStore.AuthenticatorKeyLoginProvider, PlatformUserStore.AuthenticatorKeyName, cancellationToken)
            .ConfigureAwait(false);

        IdentityResult disabled = await userManager.SetTwoFactorEnabledAsync(account, enabled: false).ConfigureAwait(false);

        if (!disabled.Succeeded)
        {
            throw new InvalidOperationException("TOTP could not be disabled.");
        }

        string clientAddressHash = await addressHasher.HashAsync(command.ClientAddress, cancellationToken).ConfigureAwait(false);

        _ = platform.AuditEntries.Add(new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            OccurredAt = now,
            ActorAccountId = account.Id,
            Action = AuditActions.TotpDisabled,
            SubjectId = account.Id,
            ClientAddressHash = clientAddressHash,
        });

        return (DisableTotpOutcome.Disabled, new SendSecurityNotificationEmailCommand(account.Id, SecurityNotificationKind.TotpDisabled, now));
    }
}