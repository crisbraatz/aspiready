using System.Globalization;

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
        string issuer = options.Value.Issuer;
        string label = account.Email!;

        return new StartTotpEnrollmentResult(
            StartTotpEnrollmentOutcome.Started,
            TotpQrCode.RenderSvg(BuildUri(issuer, label, key)),
            TotpKeyFormat.Group(key),
            issuer,
            label);
    }

    private static string BuildUri(string issuer, string label, string key)
    {
        string escapedIssuer = Uri.EscapeDataString(issuer);

        return string.Create(
            CultureInfo.InvariantCulture,
            $"otpauth://totp/{escapedIssuer}:{Uri.EscapeDataString(label)}?secret={key}&issuer={escapedIssuer}&digits={TotpCodeVerifier.CodeLength}&period=30");
    }
}