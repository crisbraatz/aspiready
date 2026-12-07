using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Totp;
using Aspiready.Core.Infrastructure.Identity;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Support;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Infrastructure.Identity;

[Trait("Category", "Integration")]
public sealed class PendingAuthenticatorKeyTests : IAsyncLifetime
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
    public void TheScopeAnswersOnlyForItsAccountAndOnlyWhileLeased()
    {
        Guid accountId = Guid.CreateVersion7();

        Assert.Null(PendingAuthenticatorKeyScope.KeyFor(accountId));

        using (PendingAuthenticatorKeyScope.Begin(accountId, "PENDINGKEY"))
        {
            Assert.Equal("PENDINGKEY", PendingAuthenticatorKeyScope.KeyFor(accountId), StringComparer.Ordinal);
            Assert.Null(PendingAuthenticatorKeyScope.KeyFor(Guid.CreateVersion7()));
        }

        Assert.Null(PendingAuthenticatorKeyScope.KeyFor(accountId));
    }

    [Fact]
    public void ADisposedNestedLeaseRestoresThePreviousOne()
    {
        Guid accountId = Guid.NewGuid();

        using (PendingAuthenticatorKeyScope.Begin(accountId, "OUTERKEY"))
        {
            using (PendingAuthenticatorKeyScope.Begin(accountId, "INNERKEY"))
            {
                Assert.Equal("INNERKEY", PendingAuthenticatorKeyScope.KeyFor(accountId));
            }

            Assert.Equal("OUTERKEY", PendingAuthenticatorKeyScope.KeyFor(accountId));
        }

        Assert.Null(PendingAuthenticatorKeyScope.KeyFor(accountId));
    }

    [Fact]
    public async Task ACodeOfThePendingSecretVerifiesAndTheStoredSecretIsUnchanged()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, string storedKey, string pendingKey) = await PrepareAsync().ConfigureAwait(true);
        string code = TotpGenerator.Generate(pendingKey, DateTimeOffset.UtcNow);

        TotpVerificationResult result = await VerifyPendingAsync(api, accountId, pendingKey, code, fixture.Time.GetUtcNow()).ConfigureAwait(true);

        Assert.Equal(TotpVerificationResult.Valid, result);
        Assert.Equal(storedKey, await StoredKeyAsync(api, accountId).ConfigureAwait(true));
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            TotpCodeUse use = await platform.TotpCodeUses.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(accountId, use.AccountId);
            Assert.Equal(TokenHasher.Hash(code), use.CodeHash, StringComparer.Ordinal);
        }
    }

    [Fact]
    public async Task ACodeOfTheStoredSecretIsRejectedByThePendingCheckAndNothingIsClaimed()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, string storedKey, string pendingKey) = await PrepareAsync().ConfigureAwait(true);
        string code = TotpGenerator.Generate(storedKey, DateTimeOffset.UtcNow);

        TotpVerificationResult result = await VerifyPendingAsync(api, accountId, pendingKey, code, fixture.Time.GetUtcNow()).ConfigureAwait(true);

        Assert.Equal(TotpVerificationResult.Rejected, result);
        Assert.Equal(0L, await UseCountAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task TheNormalCheckIsUnaffectedBeforeAndAfterThePendingCheck()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, string storedKey, string pendingKey) = await PrepareAsync().ConfigureAwait(true);
        string pendingCode = TotpGenerator.Generate(pendingKey, DateTimeOffset.UtcNow);
        string storedCode = TotpGenerator.Generate(storedKey, DateTimeOffset.UtcNow);

        TotpVerificationResult beforePending = await VerifyStoredAsync(api, accountId, pendingCode, fixture.Time.GetUtcNow()).ConfigureAwait(true);
        TotpVerificationResult pending = await VerifyPendingAsync(api, accountId, pendingKey, pendingCode, fixture.Time.GetUtcNow()).ConfigureAwait(true);
        TotpVerificationResult afterPending = await VerifyStoredAsync(api, accountId, storedCode, fixture.Time.GetUtcNow()).ConfigureAwait(true);

        Assert.Equal(TotpVerificationResult.Rejected, beforePending);
        Assert.Equal(TotpVerificationResult.Valid, pending);
        Assert.Equal(TotpVerificationResult.Valid, afterPending);
    }

    [Fact]
    public async Task APendingCodeCannotBeReplayedAndAMalformedOneIsNotChecked()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, _, string pendingKey) = await PrepareAsync().ConfigureAwait(true);
        string code = TotpGenerator.Generate(pendingKey, DateTimeOffset.UtcNow);

        TotpVerificationResult first = await VerifyPendingAsync(api, accountId, pendingKey, code, fixture.Time.GetUtcNow()).ConfigureAwait(true);
        TotpVerificationResult replay = await VerifyPendingAsync(api, accountId, pendingKey, code, fixture.Time.GetUtcNow()).ConfigureAwait(true);
        TotpVerificationResult malformed = await VerifyPendingAsync(api, accountId, pendingKey, "12345", fixture.Time.GetUtcNow()).ConfigureAwait(true);

        Assert.Equal(TotpVerificationResult.Valid, first);
        Assert.Equal(TotpVerificationResult.Rejected, replay);
        Assert.Equal(TotpVerificationResult.Malformed, malformed);
    }

    [Fact]
    public async Task ConcurrentLeasesDoNotSeeEachOther()
    {
        Guid accountId = Guid.CreateVersion7();

        string?[] seen = await Task.WhenAll(ReadAfterYieldAsync(accountId, "FIRSTKEY"), ReadAfterYieldAsync(accountId, "SECONDKEY")).ConfigureAwait(true);

        Assert.Equal(["FIRSTKEY", "SECONDKEY"], seen);
        Assert.Null(PendingAuthenticatorKeyScope.KeyFor(accountId));
    }

    private static async Task<(IntegrationFixture Fixture, ApiFactory Api, Guid AccountId, string StoredKey, string PendingKey)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(false);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services).ConfigureAwait(false);
        string storedKey = await TotpSeed.EnableAsync(api.Services, accountId).ConfigureAwait(false);
        string pendingKey = await NewKeyAsync(api.Services).ConfigureAwait(false);

        return (fixture, api, accountId, storedKey, pendingKey);
    }

    private static async Task<string> NewKeyAsync(IServiceProvider services)
    {
        return await PlatformScope.RunAsync(services, provider => Task.FromResult(provider.GetRequiredService<UserManager<Account>>().GenerateNewAuthenticatorKey())).ConfigureAwait(false);
    }

    private static async Task<string?> ReadAfterYieldAsync(Guid accountId, string key)
    {
        using (PendingAuthenticatorKeyScope.Begin(accountId, key))
        {
            await Task.Yield();
            await Task.Delay(TimeSpan.FromMilliseconds(20), TestContext.Current.CancellationToken).ConfigureAwait(false);

            return PendingAuthenticatorKeyScope.KeyFor(accountId);
        }
    }

    private static async Task<string?> StoredKeyAsync(ApiFactory api, Guid accountId)
    {
        return await PlatformScope.RunAsync(api.Services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();

            return await users.GetAuthenticatorKeyAsync((await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    private static async Task<TotpVerificationResult> VerifyPendingAsync(ApiFactory api, Guid accountId, string pendingKey, string code, DateTimeOffset now)
    {
        return await PlatformScope.RunAsync(api.Services, async provider =>
        {
            Account account = (await provider.GetRequiredService<UserManager<Account>>().FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;

            return await provider.GetRequiredService<TotpCodeVerifier>().VerifyPendingAsync(account, pendingKey, code, now, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    private static async Task<TotpVerificationResult> VerifyStoredAsync(ApiFactory api, Guid accountId, string code, DateTimeOffset now)
    {
        return await PlatformScope.RunAsync(api.Services, async provider =>
        {
            Account account = (await provider.GetRequiredService<UserManager<Account>>().FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;

            return await provider.GetRequiredService<TotpCodeVerifier>().VerifyAsync(account, code, now, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    private static async Task<long> UseCountAsync(IntegrationFixture fixture)
    {
        return await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, "SELECT count(*) FROM \"TotpCodeUses\"", TestContext.Current.CancellationToken).ConfigureAwait(false);
    }
}