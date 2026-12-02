using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Infrastructure.Identity;
using Aspiready.Tests.Infrastructure;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Support;

internal static class TotpFlow
{
    public const string EnrollmentPath = "/api/account/totp/enrollment";

    public const string ConfirmationPath = "/api/account/totp/enrollment/confirmation";

    public const string DisablePath = "/api/account/totp/disable";

    public static async Task<HttpResponseMessage> StartAsync(ApiSession session, Guid? grantId)
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.PostAsync(EnrollmentPath, new { grantId }).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> ConfirmAsync(ApiSession session, Guid? grantId, string? code)
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.PostAsync(ConfirmationPath, new { grantId, code }).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> DisableAsync(ApiSession session, Guid? grantId)
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.PostAsync(DisablePath, new { grantId }).ConfigureAwait(false);
    }

    public static async Task<Guid> DisableGrantedAsync(ApiSession session, SignInAccount account, string key, uint signCount = 1)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(account);

        (Guid grantId, string options) = await GrantFlow.BeginSucceededAsync(session, Core.Features.Accounts.Grants.SensitiveOperations.TotpDisable).ConfigureAwait(false);
        using HttpResponseMessage passkey = await GrantFlow.PasskeyAsync(session, grantId, account.Authenticator.Get(options, account.AccountId.ToString(), signCount)).ConfigureAwait(false);
        Assert.Equal(System.Net.HttpStatusCode.OK, passkey.StatusCode);
        using HttpResponseMessage code = await GrantFlow.CodeAsync(session, grantId, TotpSeed.CurrentCode(key)).ConfigureAwait(false);
        Assert.Equal(System.Net.HttpStatusCode.NoContent, code.StatusCode);

        return grantId;
    }

    public static async Task<string?> KeyAsync(IServiceProvider services, Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(services);

        return await PlatformScope.RunAsync(services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();
            Account account = (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;

            return await users.GetAuthenticatorKeyAsync(account).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    public static async Task<string?> RawKeyAsync(IntegrationFixture fixture, Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        long rows = await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, $"SELECT count(*) FROM \"AspNetUserTokens\" WHERE \"UserId\" = '{accountId}' AND \"Name\" = '{PlatformUserStore.AuthenticatorKeyName}'", TestContext.Current.CancellationToken).ConfigureAwait(false);

        return rows == 0
            ? null
            : await Sql.ScalarAsync<string>(fixture.PlatformConnectionString, $"SELECT \"Value\" FROM \"AspNetUserTokens\" WHERE \"UserId\" = '{accountId}' AND \"Name\" = '{PlatformUserStore.AuthenticatorKeyName}'", TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public static async Task<bool> EnabledAsync(IntegrationFixture fixture, Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        return await Sql.ScalarAsync<bool>(fixture.PlatformConnectionString, $"SELECT \"TwoFactorEnabled\" FROM \"AspNetUsers\" WHERE \"Id\" = '{accountId}'", TestContext.Current.CancellationToken).ConfigureAwait(false);
    }
}