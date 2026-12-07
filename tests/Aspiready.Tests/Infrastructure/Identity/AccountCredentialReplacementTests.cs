using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Accounts.SignIn;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Support;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Infrastructure.Identity;

[Trait("Category", "Integration")]
public sealed class AccountCredentialReplacementTests : IAsyncLifetime
{
    private const string OldRecoveryKeyHash = "old-recovery-key-hash";

    private const string NewRecoveryKeyHash = "new-recovery-key-hash";

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task TheWholeReplacementCommitsInOneTransactionWithoutAConcurrencyException()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, string oldKey) = await PrepareAsync().ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();
        UserPasskeyInfo replacement = await AttestAsync(api.Services, accountId, authenticator).ConfigureAwait(true);

        string stampBefore = await ReplaceAsync(api.Services, fixture.Time, accountId, replacement, failAfterChanges: false, afterLock: null).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Account account = await platform.Users.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            List<byte[]> credentials = await platform.UserPasskeys.AsNoTracking().Select(passkey => passkey.CredentialId).ToListAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(NewRecoveryKeyHash, account.RecoveryKeyHash, StringComparer.Ordinal);
            Assert.Null(account.RecoveryKeyAcknowledgedAt);
            Assert.NotEqual(stampBefore, account.SecurityStamp, StringComparer.Ordinal);
            Assert.True(account.TwoFactorEnabled);
            Assert.Equal(replacement.CredentialId, Assert.Single(credentials));
            Assert.Equal(0, await platform.SignInChallenges.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(accountId, (await platform.DeviceSessions.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).AccountId);
        }

        string newKey = (await StoredKeyAsync(api, accountId).ConfigureAwait(true))!;

        Assert.NotEqual(oldKey, newKey, StringComparer.Ordinal);
        Assert.Equal(1L, await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, $"SELECT count(*) FROM \"AspNetUserTokens\" WHERE \"UserId\" = '{accountId}'", TestContext.Current.CancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task AFailureAfterTheChangesLeavesTheDatabaseUnchanged()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, string oldKey) = await PrepareAsync().ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();
        UserPasskeyInfo replacement = await AttestAsync(api.Services, accountId, authenticator).ConfigureAwait(true);
        Guid oldSessionId = await SessionIdAsync(fixture).ConfigureAwait(true);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => ReplaceAsync(api.Services, fixture.Time, accountId, replacement, failAfterChanges: true, afterLock: null)).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Account account = await platform.Users.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            List<byte[]> credentials = await platform.UserPasskeys.AsNoTracking().Select(passkey => passkey.CredentialId).ToListAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(OldRecoveryKeyHash, account.RecoveryKeyHash, StringComparer.Ordinal);
            _ = Assert.NotNull(account.RecoveryKeyAcknowledgedAt);
            Assert.NotEqual(replacement.CredentialId, Assert.Single(credentials));
            Assert.Equal(1, await platform.SignInChallenges.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(oldSessionId, (await platform.DeviceSessions.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).Id);
        }

        Assert.Equal(oldKey, await StoredKeyAsync(api, accountId).ConfigureAwait(true));
    }

    [Fact]
    public async Task TwoConcurrentReplacementsOfOneAccountRunOneAfterTheOther()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId, _) = await PrepareAsync().ConfigureAwait(true);
        using SoftwareAuthenticator firstAuthenticator = new();
        using SoftwareAuthenticator secondAuthenticator = new();
        UserPasskeyInfo first = await AttestAsync(api.Services, accountId, firstAuthenticator).ConfigureAwait(true);
        UserPasskeyInfo second = await AttestAsync(api.Services, accountId, secondAuthenticator).ConfigureAwait(true);
        TaskCompletionSource firstHoldsTheLock = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseFirst = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Task<string> firstUnit = ReplaceAsync(api.Services, fixture.Time, accountId, first, failAfterChanges: false, async () =>
        {
            firstHoldsTheLock.SetResult();
            await releaseFirst.Task.ConfigureAwait(false);
        });
        await firstHoldsTheLock.Task.ConfigureAwait(true);

        Task<string> secondUnit = ReplaceAsync(api.Services, fixture.Time, accountId, second, failAfterChanges: false, afterLock: null);
        Task finishedEarly = await Task.WhenAny(secondUnit, Task.Delay(TimeSpan.FromMilliseconds(750), TestContext.Current.CancellationToken)).ConfigureAwait(true);

        Assert.NotSame(secondUnit, finishedEarly);

        releaseFirst.SetResult();
        string stampSeenByFirst = await firstUnit.ConfigureAwait(true);
        string stampSeenBySecond = await secondUnit.ConfigureAwait(true);

        Assert.NotEqual(stampSeenByFirst, stampSeenBySecond, StringComparer.Ordinal);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            List<byte[]> credentials = await platform.UserPasskeys.AsNoTracking().Select(passkey => passkey.CredentialId).ToListAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(second.CredentialId, Assert.Single(credentials));
        }
    }

    private static async Task<(IntegrationFixture Fixture, ApiFactory Api, Guid AccountId, string OldKey)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(false);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services).ConfigureAwait(false);
        string oldKey = await TotpSeed.EnableAsync(api.Services, accountId).ConfigureAwait(false);
        using SoftwareAuthenticator existing = new();
        await AttachPasskeyAsync(api.Services, accountId, existing).ConfigureAwait(false);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            Account account = await platform.Users.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

            account.RecoveryKeyHash = OldRecoveryKeyHash;
            account.RecoveryKeyCreatedAt = fixture.Time.GetUtcNow();
            account.RecoveryKeyAcknowledgedAt = fixture.Time.GetUtcNow();
            _ = platform.SignInChallenges.Add(new SignInChallenge
            {
                Id = Guid.CreateVersion7(fixture.Time.GetUtcNow()),
                AccountId = accountId,
                CreatedAt = fixture.Time.GetUtcNow(),
                ExpiresAt = fixture.Time.GetUtcNow() + SignInChallenge.Lifetime,
            });
            _ = DeviceSessionStarter.Start(platform, accountId, "Mozilla/5.0", "address-hash", fixture.Time.GetUtcNow());
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }

        return (fixture, api, accountId, oldKey);
    }

    private static async Task AttachPasskeyAsync(IServiceProvider services, Guid accountId, SoftwareAuthenticator authenticator)
    {
        PasskeyCeremony ceremony = new(services);
        string options = await ceremony.RunAsync(signInManager => signInManager.MakePasskeyCreationOptionsAsync(new PasskeyUserEntity
        {
            Id = accountId.ToString(),
            Name = "totp@example.test",
            DisplayName = "Totp Person",
        })).ConfigureAwait(false);
        PasskeyAttestationResult attestation = await ceremony.RunAsync(signInManager => signInManager.PerformPasskeyAttestationAsync(authenticator.Create(options))).ConfigureAwait(false);
        Assert.True(attestation.Succeeded);

        _ = await PlatformScope.RunAsync(services, async provider =>
        {
            Account account = (await provider.GetRequiredService<UserManager<Account>>().FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;
            await provider.GetRequiredService<IUserPasskeyStore<Account>>().AddOrUpdatePasskeyAsync(account, attestation.Passkey!, TestContext.Current.CancellationToken).ConfigureAwait(false);

            return account;
        }).ConfigureAwait(false);
    }

    private static async Task<string> ReplaceAsync(IServiceProvider services, TimeProvider time, Guid accountId, UserPasskeyInfo passkey, bool failAfterChanges, Func<Task>? afterLock)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        DateTimeOffset now = time.GetUtcNow();
        AsyncServiceScope scope = services.CreateAsyncScope();

        await using (scope.ConfigureAwait(false))
        {
            IServiceProvider provider = scope.ServiceProvider;
            PlatformDbContext platform = provider.GetRequiredService<PlatformDbContext>();
            IDbContextTransaction transaction = await platform.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            await using (transaction.ConfigureAwait(false))
            {
                await AccountRowLock.AcquireAsync(platform, accountId, cancellationToken).ConfigureAwait(false);

                if (afterLock is not null)
                {
                    await afterLock().ConfigureAwait(false);
                }

                Account account = await platform.Users.SingleAsync(candidate => candidate.Id == accountId, cancellationToken).ConfigureAwait(false);
                string stampSeen = account.SecurityStamp!;

                _ = await platform.UserPasskeys.Where(candidate => candidate.UserId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                await provider.GetRequiredService<IUserPasskeyStore<Account>>().AddOrUpdatePasskeyAsync(account, passkey, cancellationToken).ConfigureAwait(false);
                await ((IUserAuthenticatorKeyStore<Account>)provider.GetRequiredService<IUserStore<Account>>()).SetAuthenticatorKeyAsync(account, provider.GetRequiredService<UserManager<Account>>().GenerateNewAuthenticatorKey(), cancellationToken).ConfigureAwait(false);

                account.RecoveryKeyHash = NewRecoveryKeyHash;
                account.RecoveryKeyCreatedAt = now;
                account.RecoveryKeyAcknowledgedAt = null;
                account.SecurityStamp = Guid.NewGuid().ToString("N");
                account.ConcurrencyStamp = Guid.NewGuid().ToString("N");

                _ = await platform.DeviceSessions.Where(candidate => candidate.AccountId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                _ = await platform.SignInChallenges.Where(candidate => candidate.AccountId == accountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
                _ = DeviceSessionStarter.Start(platform, accountId, "Mozilla/5.0", "address-hash", now);
                _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                if (failAfterChanges)
                {
                    throw new InvalidOperationException("Forced failure after the changes.");
                }

                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

                return stampSeen;
            }
        }
    }

    private static async Task<UserPasskeyInfo> AttestAsync(IServiceProvider services, Guid accountId, SoftwareAuthenticator authenticator)
    {
        PasskeyCeremony ceremony = new(services);
        string options = await ceremony.RunAsync(signInManager => signInManager.MakePasskeyCreationOptionsAsync(new PasskeyUserEntity
        {
            Id = accountId.ToString(),
            Name = "totp@example.test",
            DisplayName = "Totp Person",
        })).ConfigureAwait(false);
        PasskeyAttestationResult attestation = await ceremony.RunAsync(signInManager => signInManager.PerformPasskeyAttestationAsync(authenticator.Create(options))).ConfigureAwait(false);
        Assert.True(attestation.Succeeded);

        return attestation.Passkey;
    }

    private static async Task<string?> StoredKeyAsync(ApiFactory api, Guid accountId)
    {
        return await PlatformScope.RunAsync(api.Services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();

            return await users.GetAuthenticatorKeyAsync((await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    private static async Task<Guid> SessionIdAsync(IntegrationFixture fixture)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.DeviceSessions.Select(session => session.Id).SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}