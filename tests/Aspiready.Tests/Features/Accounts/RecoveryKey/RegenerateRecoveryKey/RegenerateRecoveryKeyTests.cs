using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Security;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Accounts.Notifications.SendSecurityNotificationEmail;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Core.Features.Accounts.RecoveryKey;
using Aspiready.Core.Features.Accounts.RecoveryKey.RegenerateRecoveryKey;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Features.Accounts.RecoveryKey.RegenerateRecoveryKey;

[Trait("Category", "Integration")]
public sealed class RegenerateRecoveryKeyTests : IAsyncLifetime
{
    private const string Path = "/api/account/recovery-key";

    private const string AcknowledgmentPath = "/api/account/recovery-key/acknowledgment";

    public async ValueTask InitializeAsync()
    {
        await RecoveryFlow.PrepareAsync(await IntegrationFixture.GetSharedAsync().ConfigureAwait(false)).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task RegeneratingReturnsTheKeyOnceStoresOnlyItsHashAndKeepsEverySession()
    {
        (IntegrationFixture fixture, _, SignInAccount account, ApiSession session, string oldKey) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid otherDevice = (await SessionSeed.StartAsync(fixture, account.AccountId).ConfigureAwait(true)).SessionId;
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.RecoveryKeyRegenerate).ConfigureAwait(true);
        long sessionsBefore = await SessionCountAsync(fixture).ConfigureAwait(true);

        using HttpResponseMessage response = await RegenerateAsync(session, grantId).ConfigureAwait(true);
        using HttpResponseMessage probe = await session.GetAsync("/api/account/security").ConfigureAwait(true);

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        string newKey = body.RootElement.GetProperty("recoveryKey").GetString()!;
        Account stored = await LoadAccountAsync(fixture, account.AccountId).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.NotEqual(oldKey, newKey, StringComparer.Ordinal);
        Assert.Equal(TokenHasher.Hash(RecoveryKeyGenerator.Normalize(newKey)!), stored.RecoveryKeyHash);
        Assert.NotEqual(TokenHasher.Hash(RecoveryKeyGenerator.Normalize(oldKey)!), stored.RecoveryKeyHash, StringComparer.Ordinal);
        Assert.Equal(fixture.Time.GetStorableUtcNow(), stored.RecoveryKeyCreatedAt);
        Assert.Null(stored.RecoveryKeyAcknowledgedAt);
        Assert.Equal(GrantState.Consumed, (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
        Assert.Equal(HttpStatusCode.OK, probe.StatusCode);
        Assert.Equal(sessionsBefore, await SessionCountAsync(fixture).ConfigureAwait(true));
        Assert.Equal(1L, await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, $"SELECT count(*) FROM \"DeviceSessions\" WHERE \"Id\" = '{otherDevice}'", TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Equal(0L, await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, $"SELECT count(*) FROM \"AspNetUsers\" WHERE \"RecoveryKeyHash\" = '{newKey}'", TestContext.Current.CancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task TheOldKeyFailsARecoveryProofAtOnceAndTheNewKeyOpensTheSession()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session, string oldKey) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.RecoveryKeyRegenerate).ConfigureAwait(true);
        using HttpResponseMessage response = await RegenerateAsync(session, grantId).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        string newKey = body.RootElement.GetProperty("recoveryKey").GetString()!;
        using ApiSession recovery = await RecoveryFlow.StartedAsync(api, InvitationSeed.DefaultEmail).ConfigureAwait(true);
        await RecoveryFlow.IssueCodeAsync(fixture, "042917").ConfigureAwait(true);

        using HttpResponseMessage old = await RecoveryFlow.ProofAsync(recovery, "042917", oldKey).ConfigureAwait(true);
        using HttpResponseMessage current = await RecoveryFlow.ProofAsync(recovery, "042917", newKey).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(old, HttpStatusCode.BadRequest, "recovery.proofInvalid").ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
    }

    [Fact]
    public async Task RegeneratingEndsEveryOpenRecoveryOfTheAccount()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session, string oldKey) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        using ApiSession opened = await RecoveryFlow.OpenSessionAsync(api, fixture, InvitationSeed.DefaultEmail, oldKey).ConfigureAwait(true);
        using ApiSession pending = await RecoveryFlow.StartedAsync(api, InvitationSeed.DefaultEmail, clientAddress: "203.0.113.60").ConfigureAwait(true);
        Guid pendingId = (await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).Single(recovery => recovery.Stage == RecoveryStage.ProofPending).Id;
        await RecoveryFlow.IssueCodeAsync(fixture, "042917", recoveryId: pendingId).ConfigureAwait(true);
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.RecoveryKeyRegenerate).ConfigureAwait(true);
        using HttpResponseMessage regenerated = await RegenerateAsync(session, grantId).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await regenerated.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        string newKey = body.RootElement.GetProperty("recoveryKey").GetString()!;

        using HttpResponseMessage completion = await RecoveryFlow.CompleteAsync(opened).ConfigureAwait(true);
        using HttpResponseMessage proof = await RecoveryFlow.ProofAsync(pending, "042917", newKey).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(completion, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(proof, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        Assert.Empty(await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task TheAcknowledgmentIsClearedAndCanBeRecordedAgain()
    {
        (IntegrationFixture fixture, _, SignInAccount account, ApiSession session, _) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.RecoveryKeyRegenerate).ConfigureAwait(true);
        using HttpResponseMessage regenerated = await RegenerateAsync(session, grantId).ConfigureAwait(true);

        using HttpResponseMessage before = await session.GetAsync("/api/account/security").ConfigureAwait(true);
        using HttpResponseMessage acknowledged = await session.PostAsync(AcknowledgmentPath, body: null).ConfigureAwait(true);
        using HttpResponseMessage after = await session.GetAsync("/api/account/security").ConfigureAwait(true);

        using JsonDocument first = JsonDocument.Parse(await before.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        using JsonDocument second = JsonDocument.Parse(await after.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Equal(HttpStatusCode.Created, regenerated.StatusCode);
        Assert.False(first.RootElement.GetProperty("recoveryKeyAcknowledged").GetBoolean());
        Assert.Equal(fixture.Time.GetStorableUtcNow(), first.RootElement.GetProperty("recoveryKeyCreatedAt").GetDateTimeOffset());
        Assert.Equal(HttpStatusCode.NoContent, acknowledged.StatusCode);
        Assert.True(second.RootElement.GetProperty("recoveryKeyAcknowledged").GetBoolean());
    }

    [Fact]
    public async Task AGrantWorksOnceAndTheSecondUseChangesNothing()
    {
        (IntegrationFixture fixture, _, SignInAccount account, ApiSession session, _) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.RecoveryKeyRegenerate).ConfigureAwait(true);
        using HttpResponseMessage first = await RegenerateAsync(session, grantId).ConfigureAwait(true);
        string hashAfterFirst = (await LoadAccountAsync(fixture, account.AccountId).ConfigureAwait(true)).RecoveryKeyHash!;

        using HttpResponseMessage second = await RegenerateAsync(session, grantId).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(second, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(hashAfterFirst, (await LoadAccountAsync(fixture, account.AccountId).ConfigureAwait(true)).RecoveryKeyHash);
    }

    [Fact]
    public async Task AGrantForAnotherActionIsRefusedAndTheKeyStaysTheSame()
    {
        (IntegrationFixture fixture, _, SignInAccount account, ApiSession session, _) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        string hashBefore = (await LoadAccountAsync(fixture, account.AccountId).ConfigureAwait(true)).RecoveryKeyHash!;
        Guid otherAction = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.TotpEnable).ConfigureAwait(true);

        using HttpResponseMessage response = await RegenerateAsync(session, otherAction).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        Assert.Equal(hashBefore, (await LoadAccountAsync(fixture, account.AccountId).ConfigureAwait(true)).RecoveryKeyHash);
        Assert.Equal(GrantState.Granted, (await GrantFlow.LoadAsync(fixture, otherAction).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task AMissingGrantIsRequiredAndAnUnknownGrantIsInvalid()
    {
        (IntegrationFixture fixture, _, SignInAccount account, ApiSession session, _) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        string hashBefore = (await LoadAccountAsync(fixture, account.AccountId).ConfigureAwait(true)).RecoveryKeyHash!;

        using HttpResponseMessage missing = await RegenerateAsync(session, grantId: null).ConfigureAwait(true);
        using HttpResponseMessage unknown = await RegenerateAsync(session, Guid.NewGuid()).ConfigureAwait(true);

        using JsonDocument required = await ProblemAssert.HoldsAsync(missing, HttpStatusCode.Forbidden, "grant.required").ConfigureAwait(true);
        using JsonDocument invalid = await ProblemAssert.HoldsAsync(unknown, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        Assert.Equal(hashBefore, (await LoadAccountAsync(fixture, account.AccountId).ConfigureAwait(true)).RecoveryKeyHash);
    }

    [Fact]
    public async Task AnAnonymousRequestGets401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await RegenerateAsync(anonymous, Guid.NewGuid()).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    [Fact]
    public async Task RegeneratingWritesTheAuditEntryAndQueuesTheNotification()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session, _) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.RecoveryKeyRegenerate).ConfigureAwait(true);
        RegenerateRecoveryKeyCommand command = new(account.AccountId, grantId, "203.0.113.9");

        (RegenerateRecoveryKeyResult result, SendSecurityNotificationEmailCommand? notification) = await PlatformScope.RunAsync(api.Services, async provider =>
            await RegenerateRecoveryKeyHandler.HandleAsync(
                command,
                provider.GetRequiredService<PlatformDbContext>(),
                provider.GetRequiredService<ClientAddressHasher>(),
                provider.GetRequiredService<TimeProvider>(),
                TestContext.Current.CancellationToken).ConfigureAwait(false)).ConfigureAwait(true);

        Assert.Equal(RegenerateRecoveryKeyOutcome.Regenerated, result.Outcome);
        Assert.Equal(new SendSecurityNotificationEmailCommand(account.AccountId, SecurityNotificationKind.RecoveryKeyRegenerated, fixture.Time.GetStorableUtcNow()), notification);
        await AssertAuditAsync(fixture, account.AccountId).ConfigureAwait(true);
    }

    [Fact]
    public async Task ConcurrentRegenerationsWithOneGrantHaveOneWinner()
    {
        (IntegrationFixture fixture, _, SignInAccount account, ApiSession session, _) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.RecoveryKeyRegenerate).ConfigureAwait(true);

        HttpStatusCode[] statuses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => StatusAsync(session, grantId))).ConfigureAwait(true);

        Assert.Equal(1, statuses.Count(status => status == HttpStatusCode.Created));
        Assert.Equal(3, statuses.Count(status => status == HttpStatusCode.Forbidden));
        _ = Assert.Single(await RegenerationAuditsAsync(fixture).ConfigureAwait(true));
    }

    private static async Task<HttpStatusCode> StatusAsync(ApiSession session, Guid grantId)
    {
        using HttpResponseMessage response = await RegenerateAsync(session, grantId).ConfigureAwait(false);

        return response.StatusCode;
    }

    private static async Task<IReadOnlyList<AuditEntry>> RegenerationAuditsAsync(IntegrationFixture fixture)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.AuditEntries.AsNoTracking().Where(entry => entry.Action == AuditActions.RecoveryKeyRegenerated).ToListAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<HttpResponseMessage> RegenerateAsync(ApiSession session, Guid? grantId)
    {
        return await session.PostAsync(Path, new { grantId }).ConfigureAwait(false);
    }

    private static async Task<Account> LoadAccountAsync(IntegrationFixture fixture, Guid accountId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Users.AsNoTracking().SingleAsync(candidate => candidate.Id == accountId, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<long> SessionCountAsync(IntegrationFixture fixture)
    {
        return await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, "SELECT count(*) FROM \"DeviceSessions\"", TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task AssertAuditAsync(IntegrationFixture fixture, Guid accountId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            AuditEntry audit = await platform.AuditEntries.AsNoTracking().SingleAsync(entry => entry.Action == AuditActions.RecoveryKeyRegenerated, TestContext.Current.CancellationToken).ConfigureAwait(false);

            Assert.Equal(accountId, audit.ActorAccountId);
            Assert.Equal(accountId, audit.SubjectId);
            Assert.False(string.IsNullOrEmpty(audit.ClientAddressHash));
            Assert.Equal(fixture.Time.GetStorableUtcNow(), audit.OccurredAt);
        }
    }

    private static async Task<(IntegrationFixture Fixture, ApiFactory Api, SignInAccount Account, ApiSession Session, string OldKey)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(false);
        GeneratedRecoveryKey oldKey = RecoveryKeyGenerator.Generate();

        await Sql.ExecuteAsync(
            fixture.PlatformConnectionString,
            $"UPDATE \"AspNetUsers\" SET \"RecoveryKeyHash\" = '{oldKey.Hash}', \"RecoveryKeyCreatedAt\" = now(), \"RecoveryKeyAcknowledgedAt\" = now() WHERE \"Id\" = '{account.AccountId}'",
            TestContext.Current.CancellationToken).ConfigureAwait(false);

        ApiSession session = await SessionSeed.SignedInAsync(api, await SessionSeed.StartAsync(fixture, account.AccountId).ConfigureAwait(false)).ConfigureAwait(false);

        return (fixture, api, account, session, oldKey.Value);
    }
}