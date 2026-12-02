using System.Security.Cryptography;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Infrastructure.Identity;
using Aspiready.Tests.Support;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Infrastructure.Identity;

[Trait("Category", "Integration")]
public sealed class AuthenticatorKeyProtectionTests : IAsyncLifetime
{
    private const string LoginProvider = "[AspNetUserStore]";

    private const string TokenName = "AuthenticatorKey";

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task TheStoredValueIsNotTheKeyAndTheKeyRoundTrips()
    {
        (IntegrationFixture fixture, IServiceProvider services, Guid accountId) = await PrepareAsync().ConfigureAwait(true);

        string key = await ResetKeyAsync(services, accountId).ConfigureAwait(true);
        string stored = await StoredValueAsync(fixture, accountId).ConfigureAwait(true);
        string? roundTripped = await ReadKeyAsync(services, accountId).ConfigureAwait(true);

        Assert.NotEqual(key, stored, StringComparer.Ordinal);
        Assert.DoesNotContain(key, stored, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(key, roundTripped);
        Assert.Matches("^[A-Z2-7]{32}$", key);
    }

    [Fact]
    public async Task TheStoredValueOnlyUnprotectsWithTheAuthenticatorKeyPurpose()
    {
        (IntegrationFixture fixture, IServiceProvider services, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        _ = await ResetKeyAsync(services, accountId).ConfigureAwait(true);
        string stored = await StoredValueAsync(fixture, accountId).ConfigureAwait(true);
        IDataProtectionProvider provider = services.GetRequiredService<IDataProtectionProvider>();

        string unprotected = provider.CreateProtector(PlatformUserStore.AuthenticatorKeyPurpose).Unprotect(stored);

        Assert.Matches("^[A-Z2-7]{32}$", unprotected);
        _ = Assert.ThrowsAny<CryptographicException>(() => provider.CreateProtector("Accounts.SignIn.Challenge").Unprotect(stored));
    }

    [Fact]
    public async Task RemovingTheAuthenticationTokenDeletesTheKeyRow()
    {
        (IntegrationFixture fixture, IServiceProvider services, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        _ = await ResetKeyAsync(services, accountId).ConfigureAwait(true);

        _ = await PlatformScope.RunAsync(services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();
            Account account = (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;
            IdentityResult removed = await users.RemoveAuthenticationTokenAsync(account, LoginProvider, TokenName).ConfigureAwait(false);
            Assert.True(removed.Succeeded);

            return removed;
        }).ConfigureAwait(true);

        Assert.Null(await ReadKeyAsync(services, accountId).ConfigureAwait(true));
        Assert.Equal(0L, await RowCountAsync(fixture, accountId).ConfigureAwait(true));
    }

    [Fact]
    public async Task ResettingTheKeyKeepsTwoFactorOffAndReplacesTheKey()
    {
        (IntegrationFixture fixture, IServiceProvider services, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        string first = await ResetKeyAsync(services, accountId).ConfigureAwait(true);

        string second = await ResetKeyAsync(services, accountId).ConfigureAwait(true);
        bool twoFactorEnabled = await PlatformScope.RunAsync(services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();

            return await users.GetTwoFactorEnabledAsync((await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!).ConfigureAwait(false);
        }).ConfigureAwait(true);

        Assert.NotEqual(first, second, StringComparer.Ordinal);
        Assert.False(twoFactorEnabled);
        Assert.Equal(1L, await RowCountAsync(fixture, accountId).ConfigureAwait(true));
        Assert.Equal(second, await ReadKeyAsync(services, accountId).ConfigureAwait(true));
    }

    private static async Task<(IntegrationFixture Fixture, IServiceProvider Services, Guid AccountId)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services).ConfigureAwait(false);

        return (fixture, api.Services, accountId);
    }

    private static async Task<string> ResetKeyAsync(IServiceProvider services, Guid accountId)
    {
        return await PlatformScope.RunAsync(services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();
            Account account = (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;
            IdentityResult reset = await users.ResetAuthenticatorKeyAsync(account).ConfigureAwait(false);
            Assert.True(reset.Succeeded);

            return (await users.GetAuthenticatorKeyAsync(account).ConfigureAwait(false))!;
        }).ConfigureAwait(false);
    }

    private static async Task<string?> ReadKeyAsync(IServiceProvider services, Guid accountId)
    {
        return await PlatformScope.RunAsync(services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();

            return await users.GetAuthenticatorKeyAsync((await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    private static async Task<string> StoredValueAsync(IntegrationFixture fixture, Guid accountId)
    {
        return await Sql.ScalarAsync<string>(fixture.PlatformConnectionString, $"SELECT \"Value\" FROM \"AspNetUserTokens\" WHERE \"UserId\" = '{accountId}' AND \"Name\" = '{TokenName}'", TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task<long> RowCountAsync(IntegrationFixture fixture, Guid accountId)
    {
        return await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, $"SELECT count(*) FROM \"AspNetUserTokens\" WHERE \"UserId\" = '{accountId}' AND \"Name\" = '{TokenName}'", TestContext.Current.CancellationToken).ConfigureAwait(false);
    }
}