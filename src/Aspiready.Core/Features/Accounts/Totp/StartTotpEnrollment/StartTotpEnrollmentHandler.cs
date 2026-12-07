using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Aspiready.Core.Features.Accounts.Totp.StartTotpEnrollment;

public static class StartTotpEnrollmentHandler
{
    public static async Task<StartTotpEnrollmentResult> HandleAsync(
        StartTotpEnrollmentCommand command,
        PlatformDbContext platform,
        UserManager<Account> userManager,
        IOptions<TotpOptions> options,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(userManager);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);

        Account? account = await platform.Users
            .SingleOrDefaultAsync(candidate => candidate.Id == command.AccountId, cancellationToken)
            .ConfigureAwait(false);

        if (account is not { Status: AccountStatus.Active })
        {
            return StartTotpEnrollmentResult.GrantInvalid;
        }

        if (account.TwoFactorEnabled)
        {
            return StartTotpEnrollmentResult.AlreadyEnabled;
        }

        GrantRequirement requirement = GrantRequirement.ForAccount(account.Id, SensitiveOperations.TotpEnable);
        bool usable = await SensitiveOperationGrantConsumer.IsUsableAsync(platform, requirement, command.GrantId, timeProvider.GetUtcNow(), cancellationToken).ConfigureAwait(false);

        if (!usable)
        {
            return StartTotpEnrollmentResult.GrantInvalid;
        }

        IdentityResult reset = await userManager.ResetAuthenticatorKeyAsync(account).ConfigureAwait(false);

        if (!reset.Succeeded)
        {
            throw new InvalidOperationException("The authenticator key could not be created.");
        }

        string key = (await userManager.GetAuthenticatorKeyAsync(account).ConfigureAwait(false))!;
        TotpAuthenticatorContent content = TotpAuthenticatorContent.Create(options.Value.Issuer, account.Email!, key);

        return new StartTotpEnrollmentResult(StartTotpEnrollmentOutcome.Started, content.QrCode, content.ManualKey, content.Issuer, content.AccountLabel);
    }
}