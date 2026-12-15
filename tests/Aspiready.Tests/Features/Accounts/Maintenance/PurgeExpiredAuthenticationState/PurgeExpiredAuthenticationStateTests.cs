using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Email;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Accounts.Maintenance.PurgeExpiredAuthenticationState;
using Aspiready.Core.Features.Accounts.Passkeys;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Accounts.SignIn;
using Aspiready.Core.Features.Accounts.Totp;
using Aspiready.Core.Infrastructure.Identity;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Aspiready.Tests.Features.Accounts.Maintenance.PurgeExpiredAuthenticationState;

[Trait("Category", "Integration")]
public sealed class PurgeExpiredAuthenticationStateTests : IAsyncLifetime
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
    public async Task ExpiredSessionsAreRemovedAndLiveOnesKept()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        DateTimeOffset now = fixture.Time.GetUtcNow();
        Guid accountId = await AddAccountAsync(fixture, "sessions@example.test").ConfigureAwait(true);
        Guid live = await AddSessionAsync(fixture, accountId, createdAt: now - TimeSpan.FromHours(1), lastUsedAt: now - TimeSpan.FromHours(1)).ConfigureAwait(true);
        Guid idle = await AddSessionAsync(fixture, accountId, createdAt: now - TimeSpan.FromHours(10), lastUsedAt: now - TimeSpan.FromHours(8)).ConfigureAwait(true);
        Guid absolute = await AddSessionAsync(fixture, accountId, createdAt: now - TimeSpan.FromHours(24), lastUsedAt: now).ConfigureAwait(true);

        PurgeExpiredAuthenticationStateResult result = await PurgeAsync(fixture).ConfigureAwait(true);

        Assert.Equal(2, result.Sessions);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Guid[] remaining = await platform.DeviceSessions.Select(session => session.Id).ToArrayAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal([live], remaining);
            Assert.DoesNotContain(idle, remaining);
            Assert.DoesNotContain(absolute, remaining);
        }
    }

    [Fact]
    public async Task ExpiredChallengesCodeUsesAndGrantsAreRemovedAndLiveOnesKept()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        DateTimeOffset now = fixture.Time.GetUtcNow();
        Guid accountId = await AddAccountAsync(fixture, "state@example.test").ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            platform.SignInChallenges.AddRange(
                new SignInChallenge { Id = Guid.CreateVersion7(), AccountId = accountId, CreatedAt = now - TimeSpan.FromMinutes(6), ExpiresAt = now - TimeSpan.FromMinutes(1) },
                new SignInChallenge { Id = Guid.CreateVersion7(), AccountId = accountId, CreatedAt = now, ExpiresAt = now + TimeSpan.FromMinutes(5) });
            platform.PasskeyChallenges.AddRange(
                new PasskeyChallenge { ChallengeHash = "expired-challenge", Kind = PasskeyChallengeKind.SignIn, CreatedAt = now - TimeSpan.FromMinutes(6), ExpiresAt = now - TimeSpan.FromMinutes(1) },
                new PasskeyChallenge { ChallengeHash = "live-challenge", Kind = PasskeyChallengeKind.SignIn, CreatedAt = now, ExpiresAt = now + TimeSpan.FromMinutes(5) });
            platform.TotpCodeUses.AddRange(
                new TotpCodeUse { AccountId = accountId, CodeHash = "expired", UsedAt = now - TimeSpan.FromMinutes(10), ExpiresAt = now - TimeSpan.FromMinutes(5) },
                new TotpCodeUse { AccountId = accountId, CodeHash = "live", UsedAt = now, ExpiresAt = now + TimeSpan.FromMinutes(5) });
            platform.SensitiveOperationGrants.AddRange(
                Grant(accountId, GrantState.Pending, createdAt: now - TimeSpan.FromMinutes(6), expiresAt: now - TimeSpan.FromMinutes(1)),
                Grant(accountId, GrantState.Granted, createdAt: now, expiresAt: now + TimeSpan.FromMinutes(5)),
                Grant(accountId, GrantState.Consumed, createdAt: now - TimeSpan.FromMinutes(10), expiresAt: now + TimeSpan.FromMinutes(5)),
                Grant(accountId, GrantState.Consumed, createdAt: now - TimeSpan.FromHours(2), expiresAt: now + TimeSpan.FromMinutes(5)),
                Grant(accountId, GrantState.Failed, createdAt: now - TimeSpan.FromHours(2), expiresAt: now + TimeSpan.FromMinutes(5)));
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        PurgeExpiredAuthenticationStateResult result = await PurgeAsync(fixture).ConfigureAwait(true);

        Assert.Equal(1, result.SignInChallenges);
        Assert.Equal(1, result.PasskeyChallenges);
        Assert.Equal(1, result.TotpCodeUses);
        Assert.Equal(3, result.Grants);
        PlatformDbContext verification = PlatformData.Open(fixture);
        await using (verification.ConfigureAwait(true))
        {
            Assert.Equal(1, await verification.SignInChallenges.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal("live-challenge", (await verification.PasskeyChallenges.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).ChallengeHash, StringComparer.Ordinal);
            Assert.Equal("live", (await verification.TotpCodeUses.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).CodeHash, StringComparer.Ordinal);
            Assert.Equal([GrantState.Granted, GrantState.Consumed], await verification.SensitiveOperationGrants.OrderBy(grant => grant.CreatedAt).Reverse().Select(grant => grant.State).ToArrayAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task PendingTotpKeysWithoutALiveEnableGrantAreRemovedAndEveryOtherKeyIsKept()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        DateTimeOffset now = fixture.Time.GetUtcNow();
        Guid orphan = await AddAccountWithKeyAsync(api, "orphan@example.test", twoFactorEnabled: false).ConfigureAwait(true);
        Guid enabled = await AddAccountWithKeyAsync(api, "enabled@example.test", twoFactorEnabled: true).ConfigureAwait(true);
        Guid withLiveGrant = await AddAccountWithKeyAsync(api, "live-grant@example.test", twoFactorEnabled: false).ConfigureAwait(true);
        Guid withExpiredGrant = await AddAccountWithKeyAsync(api, "expired-grant@example.test", twoFactorEnabled: false).ConfigureAwait(true);
        Guid withOtherAction = await AddAccountWithKeyAsync(api, "other-action@example.test", twoFactorEnabled: false).ConfigureAwait(true);
        _ = await AddAccountAsync(fixture, "no-key@example.test").ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            platform.SensitiveOperationGrants.AddRange(
                Grant(withLiveGrant, GrantState.Granted, createdAt: now, expiresAt: now + TimeSpan.FromMinutes(5)),
                Grant(withExpiredGrant, GrantState.Granted, createdAt: now - TimeSpan.FromMinutes(6), expiresAt: now - TimeSpan.FromMinutes(1)),
                Grant(withOtherAction, GrantState.Granted, createdAt: now, expiresAt: now + TimeSpan.FromMinutes(5), action: SensitiveOperations.TotpDisable));
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        PurgeExpiredAuthenticationStateResult result = await PurgeAsync(fixture).ConfigureAwait(true);

        Assert.Equal(3, result.PendingTotpKeys);
        Guid[] expectedRemoved = [.. new[] { orphan, withExpiredGrant, withOtherAction }.Order()];
        Guid[] actualRemoved = [.. (await KeyOwnersMissingAsync(fixture, [orphan, enabled, withLiveGrant, withExpiredGrant, withOtherAction]).ConfigureAwait(true)).Order()];

        Assert.Equal(expectedRemoved, actualRemoved);
        Assert.NotNull(await ReadKeyAsync(api, enabled).ConfigureAwait(true));
        Assert.NotNull(await ReadKeyAsync(api, withLiveGrant).ConfigureAwait(true));
    }

    [Fact]
    public async Task ExpiredRecoveriesAreRemovedLiveOnesAndTheAccountAreKept()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        DateTimeOffset now = fixture.Time.GetUtcNow();
        Guid accountId = await AddAccountAsync(fixture, "recoveries@example.test").ConfigureAwait(true);
        Guid expiredProof = Guid.CreateVersion7();
        Guid expiredSession = Guid.CreateVersion7();
        Guid expiringNow = Guid.CreateVersion7();
        Guid liveProof = Guid.CreateVersion7();
        Guid liveSession = Guid.CreateVersion7();
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            platform.AccountRecoveries.AddRange(
                Recovery(expiredProof, accountId, RecoveryStage.ProofPending, now, now - TimeSpan.FromMinutes(1)),
                Recovery(expiredSession, accountId, RecoveryStage.SessionOpen, now, now - TimeSpan.FromHours(1)),
                Recovery(expiringNow, accountId: null, RecoveryStage.ProofPending, now, now),
                Recovery(liveProof, accountId, RecoveryStage.ProofPending, now, now + TimeSpan.FromMinutes(1)),
                Recovery(liveSession, accountId, RecoveryStage.SessionOpen, now, now + TimeSpan.FromMinutes(15)));
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        PurgeExpiredAuthenticationStateResult result = await PurgeAsync(fixture).ConfigureAwait(true);

        Assert.Equal(3, result.Recoveries);
        PlatformDbContext verification = PlatformData.Open(fixture);
        await using (verification.ConfigureAwait(true))
        {
            Guid[] remaining = [.. (await verification.AccountRecoveries.Select(recovery => recovery.Id).ToArrayAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).Order()];

            Assert.Equal([.. new[] { liveProof, liveSession }.Order()], remaining);
            Assert.Equal(1, await verification.Users.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        }

        Assert.Contains(fixture.Logs.Messages, message => message.Contains("3 account recoveries", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExpiredEmailChangesAreRemovedLiveOnesAndTheAccountAreKept()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        DateTimeOffset now = fixture.Time.GetStorableUtcNow();
        Guid expiredAccount = await AddAccountAsync(fixture, "email-change-expired@example.test").ConfigureAwait(true);
        Guid expiredNoticeAccount = await AddAccountAsync(fixture, "email-change-notice@example.test").ConfigureAwait(true);
        Guid liveAccount = await AddAccountAsync(fixture, "email-change-live@example.test").ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            platform.AccountEmailChanges.AddRange(
                EmailChange(expiredAccount, EmailChangeState.CodePending, now, now - TimeSpan.FromMinutes(1)),
                EmailChange(expiredNoticeAccount, EmailChangeState.Confirmed, now, now),
                EmailChange(liveAccount, EmailChangeState.CodePending, now, now + TimeSpan.FromMinutes(1)));
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        PurgeExpiredAuthenticationStateResult result = await PurgeAsync(fixture).ConfigureAwait(true);

        Assert.Equal(2, result.EmailChanges);
        PlatformDbContext verification = PlatformData.Open(fixture);
        await using (verification.ConfigureAwait(true))
        {
            AccountEmailChange remaining = await verification.AccountEmailChanges.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(liveAccount, remaining.AccountId);
            Assert.Equal(3, await verification.Users.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        }

        Assert.Contains(fixture.Logs.Messages, message => message.Contains("2 e-mail changes", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RunningTwiceIsIdempotent()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        DateTimeOffset now = fixture.Time.GetUtcNow();
        Guid accountId = await AddAccountAsync(fixture, "idempotent@example.test").ConfigureAwait(true);
        _ = await AddSessionAsync(fixture, accountId, createdAt: now - TimeSpan.FromDays(3), lastUsedAt: now - TimeSpan.FromDays(3)).ConfigureAwait(true);

        PurgeExpiredAuthenticationStateResult first = await PurgeAsync(fixture).ConfigureAwait(true);
        PurgeExpiredAuthenticationStateResult second = await PurgeAsync(fixture).ConfigureAwait(true);

        Assert.Equal(1, first.Sessions);
        Assert.Equal(new PurgeExpiredAuthenticationStateResult(0, 0, 0, 0, 0, 0, 0, 0), second);
    }

    private static AccountEmailChange EmailChange(Guid accountId, EmailChangeState state, DateTimeOffset createdAt, DateTimeOffset expiresAt)
    {
        return new AccountEmailChange
        {
            Id = Guid.CreateVersion7(),
            AccountId = accountId,
            NewEmail = "purge-new@example.test",
            NormalizedNewEmail = "PURGE-NEW@EXAMPLE.TEST",
            State = state,
            CodeRequestedAt = createdAt,
            Language = "en",
            CreatedAt = createdAt,
            ExpiresAt = expiresAt,
        };
    }

    private static AccountRecovery Recovery(Guid id, Guid? accountId, RecoveryStage stage, DateTimeOffset createdAt, DateTimeOffset expiresAt)
    {
        return new AccountRecovery
        {
            Id = id,
            AccountId = accountId,
            EmailHash = "purge-recovery-hash",
            Stage = stage,
            StateVersion = Guid.NewGuid(),
            CodeRequestedAt = createdAt,
            CreatedAt = createdAt,
            ExpiresAt = expiresAt,
        };
    }

    private static SensitiveOperationGrant Grant(Guid accountId, GrantState state, DateTimeOffset createdAt, DateTimeOffset expiresAt, string action = SensitiveOperations.TotpEnable)
    {
        return new SensitiveOperationGrant
        {
            Id = Guid.CreateVersion7(),
            AccountId = accountId,
            Action = action,
            ResourceId = accountId.ToString(),
            State = state,
            CreatedAt = createdAt,
            ExpiresAt = expiresAt,
        };
    }

    private static async Task<PurgeExpiredAuthenticationStateResult> PurgeAsync(IntegrationFixture fixture)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            using ILoggerFactory loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(new CapturingLoggerProvider(fixture.Logs)));

            return await PurgeExpiredAuthenticationStateHandler.HandleAsync(
                new PurgeExpiredAuthenticationStateCommand(),
                platform,
                Options.Create(new SessionOptions()),
                fixture.Time,
                loggerFactory.CreateLogger<PurgeExpiredAuthenticationStateCommand>(),
                TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<Guid> AddAccountAsync(IntegrationFixture fixture, string email)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            Account account = new()
            {
                Id = Guid.CreateVersion7(),
                UserName = email,
                NormalizedUserName = email.ToUpperInvariant(),
                Email = email,
                NormalizedEmail = email.ToUpperInvariant(),
                EmailConfirmed = true,
                Name = "Purge Person",
                Language = "en",
                Status = AccountStatus.Active,
                CreatedAt = fixture.Time.GetUtcNow(),
            };

            _ = platform.Users.Add(account);
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

            return account.Id;
        }
    }

    private static async Task<Guid> AddSessionAsync(IntegrationFixture fixture, Guid accountId, DateTimeOffset createdAt, DateTimeOffset lastUsedAt)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            DeviceSession session = new()
            {
                Id = Guid.CreateVersion7(),
                AccountId = accountId,
                TokenHash = SessionToken.Hash(SessionToken.Generate()),
                Browser = "Chrome",
                OperatingSystem = "Linux",
                CreatedAt = createdAt,
                LastUsedAt = lastUsedAt,
            };

            _ = platform.DeviceSessions.Add(session);
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

            return session.Id;
        }
    }

    private static async Task<Guid> AddAccountWithKeyAsync(ApiFactory api, string email, bool twoFactorEnabled)
    {
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services, email).ConfigureAwait(false);

        _ = await PlatformScope.RunAsync(api.Services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();
            Account account = (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;
            Assert.True((await users.ResetAuthenticatorKeyAsync(account).ConfigureAwait(false)).Succeeded);

            return account;
        }).ConfigureAwait(false);

        if (twoFactorEnabled)
        {
            _ = await PlatformScope.RunAsync(api.Services, async provider =>
            {
                UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();
                Account account = (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;
                Assert.True((await users.SetTwoFactorEnabledAsync(account, enabled: true).ConfigureAwait(false)).Succeeded);

                return account;
            }).ConfigureAwait(false);
        }

        return accountId;
    }

    private static async Task<string?> ReadKeyAsync(ApiFactory api, Guid accountId)
    {
        return await PlatformScope.RunAsync(api.Services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();

            return await users.GetAuthenticatorKeyAsync((await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    private static async Task<Guid[]> KeyOwnersMissingAsync(IntegrationFixture fixture, Guid[] accountIds)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            Guid[] withKey = await platform.UserTokens
                .Where(token => token.LoginProvider == PlatformUserStore.AuthenticatorKeyLoginProvider && token.Name == PlatformUserStore.AuthenticatorKeyName)
                .Select(token => token.UserId)
                .ToArrayAsync(TestContext.Current.CancellationToken)
                .ConfigureAwait(false);

            return [.. accountIds.Except(withKey)];
        }
    }
}