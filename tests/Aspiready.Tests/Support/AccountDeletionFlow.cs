using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Accounts.Passkeys;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Core.Features.Accounts.SignIn;
using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Support;

internal static class AccountDeletionFlow
{
    public const string Path = "/api/account";

    public const string DeletionPath = "/api/account/deletion";

    public static async Task PrepareAsync(IntegrationFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        await fixture.DiscardWorkerAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);

        _ = await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.AccountDeletionEmailQueue).ConfigureAwait(false);
        _ = await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.MembershipNotificationEmailQueue).ConfigureAwait(false);
        _ = await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.ObjectStorageCleanupQueue).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> DeleteAsync(IntegrationFixture fixture, SeededAccount account, string? email, Guid? grantId = null)
    {
        ArgumentNullException.ThrowIfNull(account);

        return await DeleteAsync(fixture, account.Session, account.AccountId, email, grantId).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> DeleteAsync(IntegrationFixture fixture, ApiSession session, Guid accountId, string? email, Guid? grantId = null)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(session);

        Guid grant = grantId ?? await GrantAsync(fixture, accountId).ConfigureAwait(false);

        return await session.RequestAsync(HttpMethod.Delete, Path, new { grantId = grant, email }).ConfigureAwait(false);
    }

    public static async Task<Guid> GrantAsync(IntegrationFixture fixture, Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        return await GrantFlow.SeedGrantedAsync(fixture, accountId, SensitiveOperations.AccountDelete, accountId.ToString()).ConfigureAwait(false);
    }

    public static async Task AssertQueuedAsync(IntegrationFixture fixture, string queue, int expected)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        int queued = 0;

        if (expected > 0)
        {
            await Eventually.HoldsAsync(
                async () =>
                {
                    queued += await fixture.TakeRabbitMqMessagesAsync(queue).ConfigureAwait(false);

                    return queued >= expected;
                },
                $"{expected} messages are queued in {queue}").ConfigureAwait(false);
        }

        await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken).ConfigureAwait(false);
        queued += await fixture.TakeRabbitMqMessagesAsync(queue).ConfigureAwait(false);

        Assert.Equal(expected, queued);
    }

    public static async Task AssertNothingQueuedAsync(IntegrationFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken).ConfigureAwait(false);

        Assert.Equal(0, await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.AccountDeletionEmailQueue).ConfigureAwait(false));
        Assert.Equal(0, await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.MembershipNotificationEmailQueue).ConfigureAwait(false));
        Assert.Equal(0, await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.ObjectStorageCleanupQueue).ConfigureAwait(false));
    }

    public static async Task<Account> AccountAsync(IntegrationFixture fixture, Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Users.AsNoTracking().SingleAsync(account => account.Id == accountId, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    public static async Task SeedCredentialsAsync(IntegrationFixture fixture, ApiFactory api, Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(api);

        _ = await TotpSeed.EnableAsync(api.Services, accountId).ConfigureAwait(false);

        _ = await PlatformScope.RunAsync(api.Services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();
            Account account = (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;
            using SoftwareAuthenticator authenticator = new();
            UserPasskeyInfo passkey = new(authenticator.CredentialId, authenticator.CosePublicKey, DateTimeOffset.UnixEpoch, signCount: 0, transports: null, isUserVerified: true, isBackupEligible: false, isBackedUp: false, attestationObject: [], clientDataJson: []);
            IdentityResult added = await users.AddOrUpdatePasskeyAsync(account, passkey).ConfigureAwait(false);
            Assert.True(added.Succeeded);

            return account;
        }).ConfigureAwait(false);

        DateTimeOffset now = fixture.Time.GetStorableUtcNow();
        Guid grantId = await GrantFlow.SeedGrantedAsync(fixture, accountId, SensitiveOperations.EmailChange, accountId.ToString()).ConfigureAwait(false);
        _ = await EmailChangeFlow.SeedAsync(fixture, accountId, "pending-address@example.test", code: "042917").ConfigureAwait(false);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.PasskeyChallenges.Add(new PasskeyChallenge
            {
                ChallengeHash = $"challenge-{accountId:N}",
                Kind = PasskeyChallengeKind.Grant,
                GrantId = grantId,
                CreatedAt = now,
                ExpiresAt = now + SignInChallenge.Lifetime,
            });
            _ = platform.SignInChallenges.Add(new SignInChallenge { Id = Guid.CreateVersion7(now), AccountId = accountId, CreatedAt = now, ExpiresAt = now + SignInChallenge.Lifetime });
            _ = platform.AccountRecoveries.Add(new AccountRecovery
            {
                Id = Guid.CreateVersion7(now),
                AccountId = accountId,
                EmailHash = "recovery-hash",
                Stage = RecoveryStage.ProofPending,
                StateVersion = Guid.NewGuid(),
                CodeRequestedAt = now,
                CreatedAt = now,
                ExpiresAt = now + AccountRecovery.Lifetime,
            });
            _ = platform.TotpCodeUses.Add(new Core.Features.Accounts.Totp.TotpCodeUse { AccountId = accountId, CodeHash = "used-code", UsedAt = now, ExpiresAt = now + TimeSpan.FromMinutes(2) });
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}