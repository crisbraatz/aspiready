using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Totp;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Features.Accounts.Totp;

[Trait("Category", "Integration")]
public sealed class TotpCodeVerifierTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public void TheReplayWindowCoversEveryStepTheProviderAccepts()
    {
        TimeSpan acceptedSpan = TimeSpan.FromSeconds((2 + 1 + 2) * TotpGenerator.StepSeconds);

        Assert.True(TotpCodeVerifier.ReplayWindow >= acceptedSpan);
        Assert.Equal(ProductIdentity.Current.Display, new TotpOptions().Issuer, StringComparer.Ordinal);
    }

    [Fact]
    public async Task ACurrentCodeIsValidAndIsRecordedOnlyAsAHash()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, string key) = await PrepareAsync().ConfigureAwait(true);
        string code = TotpGenerator.Generate(key, DateTimeOffset.UtcNow);

        TotpVerificationResult result = await VerifyAsync(api, accountId, code, fixture.Time.GetUtcNow()).ConfigureAwait(true);

        Assert.Equal(TotpVerificationResult.Valid, result);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            TotpCodeUse use = await platform.TotpCodeUses.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(accountId, use.AccountId);
            Assert.Equal(TokenHasher.Hash(code), use.CodeHash, StringComparer.Ordinal);
            Assert.NotEqual(code, use.CodeHash, StringComparer.Ordinal);
            Assert.Equal(fixture.Time.GetUtcNow(), use.UsedAt);
            Assert.Equal(fixture.Time.GetUtcNow() + TotpCodeVerifier.ReplayWindow, use.ExpiresAt);
        }
    }

    [Fact]
    public async Task AWrongCodeIsRejectedAndNothingIsRecorded()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, string key) = await PrepareAsync().ConfigureAwait(true);
        string valid = TotpGenerator.Generate(key, DateTimeOffset.UtcNow);
        string wrong = string.Equals(valid, "000000", StringComparison.Ordinal) ? "000001" : "000000";

        TotpVerificationResult result = await VerifyAsync(api, accountId, wrong, fixture.Time.GetUtcNow()).ConfigureAwait(true);

        Assert.Equal(TotpVerificationResult.Rejected, result);
        Assert.Equal(0L, await UseCountAsync(fixture).ConfigureAwait(true));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12a456")]
    [InlineData("12-456")]
    [InlineData("12\t456")]
    [InlineData("１２３４５６")]
    public async Task AMalformedCodeIsReportedAsSuchAndNeverReachesTheProviderOrTheClaim(string? code)
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, _) = await PrepareAsync().ConfigureAwait(true);

        TotpVerificationResult result = await VerifyAsync(api, accountId, code, fixture.Time.GetUtcNow()).ConfigureAwait(true);

        Assert.Equal(TotpVerificationResult.Malformed, result);
        Assert.Equal(0L, await UseCountAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task SpacesInsideACorrectCodeAreIgnored()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, string key) = await PrepareAsync().ConfigureAwait(true);
        string code = TotpGenerator.Generate(key, DateTimeOffset.UtcNow);
        string spaced = $" {code[..3]} {code[3..]} ";

        TotpVerificationResult result = await VerifyAsync(api, accountId, spaced, fixture.Time.GetUtcNow()).ConfigureAwait(true);

        Assert.Equal(TotpVerificationResult.Valid, result);
    }

    [Fact]
    public async Task TheSameCodeIsRejectedWhenUsedAgainInsideItsWindow()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, string key) = await PrepareAsync().ConfigureAwait(true);
        string code = TotpGenerator.Generate(key, DateTimeOffset.UtcNow);

        TotpVerificationResult first = await VerifyAsync(api, accountId, code, fixture.Time.GetUtcNow()).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromSeconds(10));
        TotpVerificationResult second = await VerifyAsync(api, accountId, code, fixture.Time.GetUtcNow()).ConfigureAwait(true);

        Assert.Equal(TotpVerificationResult.Valid, first);
        Assert.Equal(TotpVerificationResult.Rejected, second);
        Assert.Equal(1L, await UseCountAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task TheSameCodeIsAcceptedForAnotherAccountWithTheSameKey()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid firstAccountId, string key) = await PrepareAsync().ConfigureAwait(true);
        Guid secondAccountId = await PlatformScope.CreateAccountAsync(api.Services, "second-totp@example.test").ConfigureAwait(true);
        await SetKeyAsync(api, secondAccountId, key).ConfigureAwait(true);
        string code = TotpGenerator.Generate(key, DateTimeOffset.UtcNow);

        TotpVerificationResult first = await VerifyAsync(api, firstAccountId, code, fixture.Time.GetUtcNow()).ConfigureAwait(true);
        TotpVerificationResult second = await VerifyAsync(api, secondAccountId, code, fixture.Time.GetUtcNow()).ConfigureAwait(true);

        Assert.Equal(TotpVerificationResult.Valid, first);
        Assert.Equal(TotpVerificationResult.Valid, second);
        Assert.Equal(2L, await UseCountAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task ConcurrentSubmissionsOfOneCodeSucceedExactlyOnce()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, string key) = await PrepareAsync().ConfigureAwait(true);
        string code = TotpGenerator.Generate(key, DateTimeOffset.UtcNow);
        DateTimeOffset now = fixture.Time.GetUtcNow();

        TotpVerificationResult[] results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => VerifyAsync(api, accountId, code, now))).ConfigureAwait(true);

        Assert.Equal(1, results.Count(result => result == TotpVerificationResult.Valid));
        Assert.Equal(7, results.Count(result => result == TotpVerificationResult.Rejected));
        Assert.Equal(1L, await UseCountAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnAccountWithoutAKeyIsRejectedWithoutError()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services).ConfigureAwait(true);

        TotpVerificationResult result = await VerifyAsync(api, accountId, "123456", fixture.Time.GetUtcNow()).ConfigureAwait(true);

        Assert.Equal(TotpVerificationResult.Rejected, result);
        Assert.Equal(0L, await UseCountAsync(fixture).ConfigureAwait(true));
    }

    private static async Task<(IntegrationFixture Fixture, ApiFactory Api, Guid AccountId, string Key)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services).ConfigureAwait(false);
        string key = await PlatformScope.RunAsync(api.Services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();
            Account account = (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;
            IdentityResult reset = await users.ResetAuthenticatorKeyAsync(account).ConfigureAwait(false);
            Assert.True(reset.Succeeded);

            return (await users.GetAuthenticatorKeyAsync(account).ConfigureAwait(false))!;
        }).ConfigureAwait(false);

        return (fixture, api, accountId, key);
    }

    private static async Task SetKeyAsync(ApiFactory api, Guid accountId, string key)
    {
        _ = await PlatformScope.RunAsync(api.Services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();
            Account account = (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;
            IUserAuthenticatorKeyStore<Account> store = (IUserAuthenticatorKeyStore<Account>)provider.GetRequiredService<IUserStore<Account>>();
            await store.SetAuthenticatorKeyAsync(account, key, TestContext.Current.CancellationToken).ConfigureAwait(false);

            return account;
        }).ConfigureAwait(false);
    }

    private static async Task<TotpVerificationResult> VerifyAsync(ApiFactory api, Guid accountId, string? code, DateTimeOffset now)
    {
        return await PlatformScope.RunAsync(api.Services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();
            Account account = (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;

            return await provider.GetRequiredService<TotpCodeVerifier>().VerifyAsync(account, code, now, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    private static async Task<long> UseCountAsync(IntegrationFixture fixture)
    {
        return await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, "SELECT count(*) FROM \"TotpCodeUses\"", TestContext.Current.CancellationToken).ConfigureAwait(false);
    }
}