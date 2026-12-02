using Aspiready.Core.Features.Accounts;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Support;

internal static class TotpSeed
{
    public static string CurrentCode(string key)
    {
        return TotpGenerator.Generate(key, DateTimeOffset.UtcNow);
    }

    public static string WrongCode(string key)
    {
        HashSet<string> accepted = [.. Enumerable.Range(-2, 5).Select(offset => TotpGenerator.Generate(key, DateTimeOffset.UtcNow.AddSeconds(offset * TotpGenerator.StepSeconds)))];

        return Enumerable.Range(0, 100).Select(candidate => candidate.ToString("D6", System.Globalization.CultureInfo.InvariantCulture)).First(candidate => !accepted.Contains(candidate));
    }

    public static async Task<string> EnableAsync(IServiceProvider services, Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(services);

        string key = await PlatformScope.RunAsync(services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();
            Account account = (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;
            IdentityResult reset = await users.ResetAuthenticatorKeyAsync(account).ConfigureAwait(false);
            Assert.True(reset.Succeeded);

            return (await users.GetAuthenticatorKeyAsync(account).ConfigureAwait(false))!;
        }).ConfigureAwait(false);

        _ = await PlatformScope.RunAsync(services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();
            Account account = (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;
            IdentityResult enabled = await users.SetTwoFactorEnabledAsync(account, enabled: true).ConfigureAwait(false);
            Assert.True(enabled.Succeeded);

            return account;
        }).ConfigureAwait(false);

        return key;
    }
}