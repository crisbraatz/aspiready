using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Accounts.Notifications.SendSecurityNotificationEmail;
using Aspiready.Core.Features.Accounts.Totp.DisableTotp;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Features.Accounts.Totp;

[Trait("Category", "Integration")]
public sealed class DisableTotpTests : IAsyncLifetime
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
    public async Task DisablingRemovesTheKeyTurnsTotpOffConsumesTheGrantAuditsAndKeepsEverySession()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session, string key) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid otherDevice = (await SessionSeed.StartAsync(fixture, account.AccountId).ConfigureAwait(true)).SessionId;
        Guid grantId = await TotpFlow.DisableGrantedAsync(session, account, key).ConfigureAwait(true);
        long sessionsBefore = await SessionCountAsync(fixture).ConfigureAwait(true);

        using HttpResponseMessage response = await TotpFlow.DisableAsync(session, grantId).ConfigureAwait(true);
        using HttpResponseMessage probe = await session.GetAsync("/api/account/security").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, probe.StatusCode);
        Assert.False(await TotpFlow.EnabledAsync(fixture, account.AccountId).ConfigureAwait(true));
        Assert.Null(await TotpFlow.RawKeyAsync(fixture, account.AccountId).ConfigureAwait(true));
        Assert.Equal(GrantState.Consumed, (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
        Assert.Equal(sessionsBefore, await SessionCountAsync(fixture).ConfigureAwait(true));
        Assert.Equal(1L, await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, $"SELECT count(*) FROM \"DeviceSessions\" WHERE \"Id\" = '{otherDevice}'", TestContext.Current.CancellationToken).ConfigureAwait(true));
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            AuditEntry audit = await platform.AuditEntries.AsNoTracking().SingleAsync(entry => entry.Action == AuditActions.TotpDisabled, TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(account.AccountId, audit.ActorAccountId);
            Assert.Equal(account.AccountId, audit.SubjectId);
            Assert.False(string.IsNullOrEmpty(audit.ClientAddressHash));
        }
    }

    [Fact]
    public async Task TheNextSignInNeedsNoCode()
    {
        (_, ApiFactory api, SignInAccount account, ApiSession session, string key) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await TotpFlow.DisableGrantedAsync(session, account, key).ConfigureAwait(true);
        using HttpResponseMessage disabled = await TotpFlow.DisableAsync(session, grantId).ConfigureAwait(true);
        using ApiSession next = new(api);

        using HttpResponseMessage signIn = await SignInFlow.SignInWithAsync(next, account, signCount: 5).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        Assert.NotNull(next.CookieValue(SignInFlow.SessionCookie));
        Assert.Null(next.CookieValue(SignInFlow.ChallengeCookie));
    }

    [Fact]
    public async Task AMissingWrongOrSpentGrantAnswers403AndKeepsTotpOn()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session, string key) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid strangerId = await PlatformScope.CreateAccountAsync(api.Services, "disable-stranger@example.test").ConfigureAwait(true);
        using ApiSession stranger = await SessionSeed.SignedInAsync(api, await SessionSeed.StartAsync(fixture, strangerId).ConfigureAwait(true)).ConfigureAwait(true);
        (Guid foreign, _) = await GrantFlow.BeginSucceededAsync(stranger, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        (Guid pending, string options) = await GrantFlow.BeginSucceededAsync(session, SensitiveOperations.TotpDisable).ConfigureAwait(true);
        Guid expiring = await TotpFlow.DisableGrantedAsync(session, account, key, signCount: 2).ConfigureAwait(true);
        fixture.Time.Advance(SensitiveOperationGrant.Lifetime);

        using HttpResponseMessage missing = await TotpFlow.DisableAsync(session, grantId: null).ConfigureAwait(true);
        using HttpResponseMessage empty = await TotpFlow.DisableAsync(session, Guid.Empty).ConfigureAwait(true);
        using HttpResponseMessage unknown = await TotpFlow.DisableAsync(session, Guid.NewGuid()).ConfigureAwait(true);
        using HttpResponseMessage notReady = await TotpFlow.DisableAsync(session, pending).ConfigureAwait(true);
        using HttpResponseMessage ofAnotherAccount = await TotpFlow.DisableAsync(session, foreign).ConfigureAwait(true);
        using HttpResponseMessage expired = await TotpFlow.DisableAsync(session, expiring).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(missing, HttpStatusCode.Forbidden, "grant.required").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(empty, HttpStatusCode.Forbidden, "grant.required").ConfigureAwait(true);
        using JsonDocument third = await ProblemAssert.HoldsAsync(unknown, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        using JsonDocument fourth = await ProblemAssert.HoldsAsync(notReady, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        using JsonDocument fifth = await ProblemAssert.HoldsAsync(ofAnotherAccount, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        using JsonDocument sixth = await ProblemAssert.HoldsAsync(expired, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        Assert.True(await TotpFlow.EnabledAsync(fixture, account.AccountId).ConfigureAwait(true));
        Assert.Equal(key, await TotpFlow.KeyAsync(api.Services, account.AccountId).ConfigureAwait(true), StringComparer.Ordinal);
        Assert.False(string.IsNullOrEmpty(options));
    }

    [Fact]
    public async Task AGrantForEnablingCannotDisableTotp()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session, string key) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await TotpFlow.DisableGrantedAsync(session, account, key).ConfigureAwait(true);
        _ = await PlatformScope.RunAsync(api.Services, async provider =>
        {
            PlatformDbContext platform = provider.GetRequiredService<PlatformDbContext>();
            _ = await platform.SensitiveOperationGrants.Where(grant => grant.Id == grantId).ExecuteUpdateAsync(setters => setters.SetProperty(grant => grant.Action, SensitiveOperations.TotpEnable), TestContext.Current.CancellationToken).ConfigureAwait(false);

            return grantId;
        }).ConfigureAwait(true);

        using HttpResponseMessage response = await TotpFlow.DisableAsync(session, grantId).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        Assert.True(await TotpFlow.EnabledAsync(fixture, account.AccountId).ConfigureAwait(true));
    }

    [Fact]
    public async Task ASpentGrantCannotBeUsedAgainAndAnAccountWithoutTotpGets409()
    {
        (IntegrationFixture fixture, _, SignInAccount account, ApiSession session, string key) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await TotpFlow.DisableGrantedAsync(session, account, key).ConfigureAwait(true);
        using HttpResponseMessage first = await TotpFlow.DisableAsync(session, grantId).ConfigureAwait(true);

        using HttpResponseMessage second = await TotpFlow.DisableAsync(session, grantId).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(second, HttpStatusCode.Conflict, "totp.notEnabled").ConfigureAwait(true);
        Assert.Equal(1L, await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, $"SELECT count(*) FROM \"AuditEntries\" WHERE \"Action\" = '{AuditActions.TotpDisabled}'", TestContext.Current.CancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task ConcurrentRequestsWithOneGrantDisableOnce()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session, string key) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await TotpFlow.DisableGrantedAsync(session, account, key).ConfigureAwait(true);

        HttpResponseMessage[] responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => TotpFlow.DisableAsync(session, grantId))).ConfigureAwait(true);

        try
        {
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.NoContent));
            Assert.All(responses.Where(response => response.StatusCode != HttpStatusCode.NoContent), response => Assert.True(response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Conflict));
            Assert.Equal(1L, await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, $"SELECT count(*) FROM \"AuditEntries\" WHERE \"Action\" = '{AuditActions.TotpDisabled}'", TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task DisablingWhenTotpIsOffAnswers409()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, await SessionSeed.StartAsync(fixture, account.AccountId).ConfigureAwait(true)).ConfigureAwait(true);

        using HttpResponseMessage response = await TotpFlow.DisableAsync(session, Guid.NewGuid()).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "totp.notEnabled").ConfigureAwait(true);
    }

    [Fact]
    public async Task AnAnonymousRequestAndAMissingAntiforgeryTokenAreRejected()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session, string key) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        using ApiSession anonymous = new(api);
        await anonymous.RefreshAntiforgeryAsync().ConfigureAwait(true);

        using HttpResponseMessage withoutSession = await TotpFlow.DisableAsync(anonymous, Guid.NewGuid()).ConfigureAwait(true);
        using HttpResponseMessage withoutToken = await session.PostAsync(TotpFlow.DisablePath, new { grantId = Guid.NewGuid() }, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(withoutSession, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(withoutToken, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        Assert.True(await TotpFlow.EnabledAsync(fixture, account.AccountId).ConfigureAwait(true));
        Assert.False(string.IsNullOrEmpty(key));
    }

    [Fact]
    public async Task DisablingQueuesTheNotificationForTheAccount()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session, string key) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await TotpFlow.DisableGrantedAsync(session, account, key).ConfigureAwait(true);
        DisableTotpCommand command = new(account.AccountId, grantId, "203.0.113.9");

        (DisableTotpOutcome outcome, SendSecurityNotificationEmailCommand? notification) = await PlatformScope.RunAsync(api.Services, async provider =>
            await DisableTotpHandler.HandleAsync(
                command,
                provider.GetRequiredService<PlatformDbContext>(),
                provider.GetRequiredService<UserManager<Account>>(),
                provider.GetRequiredService<IUserAuthenticationTokenStore<Account>>(),
                provider.GetRequiredService<ClientAddressHasher>(),
                provider.GetRequiredService<TimeProvider>(),
                TestContext.Current.CancellationToken).ConfigureAwait(false)).ConfigureAwait(true);

        Assert.Equal(DisableTotpOutcome.Disabled, outcome);
        Assert.Equal(new SendSecurityNotificationEmailCommand(account.AccountId, SecurityNotificationKind.TotpDisabled, fixture.Time.GetUtcNow()), notification);
    }

    private static async Task<(IntegrationFixture Fixture, ApiFactory Api, SignInAccount Account, ApiSession Session, string Key)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(false);
        string key = await TotpSeed.EnableAsync(api.Services, account.AccountId).ConfigureAwait(false);
        ApiSession session = await SessionSeed.SignedInAsync(api, await SessionSeed.StartAsync(fixture, account.AccountId).ConfigureAwait(false)).ConfigureAwait(false);

        return (fixture, api, account, session, key);
    }

    private static async Task<long> SessionCountAsync(IntegrationFixture fixture)
    {
        return await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, "SELECT count(*) FROM \"DeviceSessions\"", TestContext.Current.CancellationToken).ConfigureAwait(false);
    }
}