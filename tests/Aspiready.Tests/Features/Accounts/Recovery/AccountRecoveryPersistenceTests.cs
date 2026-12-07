using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Features.Accounts.Recovery;

[Trait("Category", "Integration")]
public sealed class AccountRecoveryPersistenceTests : IAsyncLifetime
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
    public async Task ARowKeepsEveryColumnAndAnUnknownAccountIsAllowed()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        DateTimeOffset now = fixture.Time.GetStorableUtcNow();
        AccountRecovery recovery = Row(now, accountId: null);
        recovery.PendingPasskey = JsonSerializer.Serialize(new { credentialId = "abc" });
        recovery.PendingTotpKey = "protected-secret";
        recovery.PasskeyChallengeHash = "challenge-hash";
        recovery.CodeHash = "code-hash";
        recovery.CodeIssuedAt = now;
        recovery.TotpConfirmedAt = now;

        PlatformDbContext writer = PlatformData.Open(fixture);
        await using (writer.ConfigureAwait(true))
        {
            _ = writer.AccountRecoveries.Add(recovery);
            _ = await writer.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        PlatformDbContext reader = PlatformData.Open(fixture);
        await using (reader.ConfigureAwait(true))
        {
            AccountRecovery stored = await reader.AccountRecoveries.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Null(stored.AccountId);
            Assert.Equal(RecoveryStage.SessionOpen, stored.Stage);
            Assert.Equal(recovery.StateVersion, stored.StateVersion);
            Assert.Equal(recovery.EmailHash, stored.EmailHash, StringComparer.Ordinal);
            Assert.Equal("code-hash", stored.CodeHash, StringComparer.Ordinal);
            Assert.Equal("protected-secret", stored.PendingTotpKey, StringComparer.Ordinal);
            Assert.Equal(now, stored.ExpiresAt);
            using JsonDocument passkey = JsonDocument.Parse(stored.PendingPasskey!);
            Assert.Equal("abc", passkey.RootElement.GetProperty("credentialId").GetString());
        }

        Assert.Equal("jsonb", await Sql.ScalarAsync<string>(fixture.PlatformConnectionString, "SELECT data_type FROM information_schema.columns WHERE table_name = 'AccountRecoveries' AND column_name = 'PendingPasskey'", TestContext.Current.CancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task DeletingTheAccountDeletesItsRecoveries()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services, "recovery-row@example.test").ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            _ = platform.AccountRecoveries.Add(Row(fixture.Time.GetStorableUtcNow(), accountId));
            _ = platform.AccountRecoveries.Add(Row(fixture.Time.GetStorableUtcNow(), accountId: null));
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        _ = await PlatformScope.RunAsync(api.Services, async provider =>
        {
            UserManager<Core.Features.Accounts.Account> users = provider.GetRequiredService<UserManager<Core.Features.Accounts.Account>>();
            IdentityResult deleted = await users.DeleteAsync((await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!).ConfigureAwait(false);
            Assert.True(deleted.Succeeded);

            return deleted;
        }).ConfigureAwait(true);

        PlatformDbContext after = PlatformData.Open(fixture);
        await using (after.ConfigureAwait(true))
        {
            Assert.Null((await after.AccountRecoveries.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).AccountId);
        }
    }

    private static AccountRecovery Row(DateTimeOffset now, Guid? accountId)
    {
        return new AccountRecovery
        {
            Id = Guid.CreateVersion7(now),
            AccountId = accountId,
            EmailHash = "email-hash",
            Stage = RecoveryStage.SessionOpen,
            StateVersion = Guid.CreateVersion7(now),
            CodeRequestedAt = now,
            CreatedAt = now,
            ExpiresAt = now,
        };
    }
}