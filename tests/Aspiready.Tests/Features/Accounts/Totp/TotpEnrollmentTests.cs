using System.Net;
using System.Text;
using System.Text.Json;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Accounts.Notifications.SendSecurityNotificationEmail;
using Aspiready.Core.Features.Accounts.Totp;
using Aspiready.Core.Features.Accounts.Totp.ConfirmTotpEnrollment;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Features.Accounts.Totp;

[Trait("Category", "Integration")]
public sealed class TotpEnrollmentTests : IAsyncLifetime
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
    public async Task StartingReturnsTheQrCodeTheGroupedKeyTheIssuerAndTheLabelWithoutCachingAndKeepsTheGrant()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.TotpEnable).ConfigureAwait(true);

        using HttpResponseMessage response = await TotpFlow.StartAsync(session, grantId).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        string key = (await TotpFlow.KeyAsync(api.Services, account.AccountId).ConfigureAwait(true))!;
        string manualKey = body.RootElement.GetProperty("manualKey").GetString()!;
        string qrCode = body.RootElement.GetProperty("qrCode").GetString()!;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Matches("^([A-Z2-7]{4} ){7}[A-Z2-7]{4}$", manualKey);
        Assert.Equal(key, manualKey.Replace(" ", string.Empty, StringComparison.Ordinal), StringComparer.Ordinal);
        Assert.Equal(ProductIdentity.Current.Display, body.RootElement.GetProperty("issuer").GetString());
        Assert.Equal(await EmailAsync(fixture, account.AccountId).ConfigureAwait(true), body.RootElement.GetProperty("accountLabel").GetString(), StringComparer.Ordinal);
        Assert.StartsWith("data:image/svg+xml;base64,", qrCode, StringComparison.Ordinal);
        Assert.StartsWith("<?xml", Encoding.UTF8.GetString(Convert.FromBase64String(qrCode["data:image/svg+xml;base64,".Length..])), StringComparison.Ordinal);
        Assert.False(await TotpFlow.EnabledAsync(fixture, account.AccountId).ConfigureAwait(true));
        Assert.Equal(GrantState.Granted, (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task StartingAgainReplacesThePendingKey()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        using HttpResponseMessage first = await TotpFlow.StartAsync(session, grantId).ConfigureAwait(true);
        string firstKey = (await TotpFlow.KeyAsync(api.Services, account.AccountId).ConfigureAwait(true))!;

        using HttpResponseMessage second = await TotpFlow.StartAsync(session, grantId).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.NotEqual(firstKey, await TotpFlow.KeyAsync(api.Services, account.AccountId).ConfigureAwait(true), StringComparer.Ordinal);
    }

    [Fact]
    public async Task StartingNeedsAReadyGrantOfTheAccountForEnablingAndStoresNoKeyOtherwise()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid strangerId = await PlatformScope.CreateAccountAsync(api.Services, "enrollment-stranger@example.test").ConfigureAwait(true);
        using ApiSession stranger = await SessionSeed.SignedInAsync(api, await SessionSeed.StartAsync(fixture, strangerId).ConfigureAwait(true)).ConfigureAwait(true);
        (Guid foreign, _) = await GrantFlow.BeginSucceededAsync(stranger, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        (Guid pending, _) = await GrantFlow.BeginSucceededAsync(session, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        Guid expiring = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.TotpEnable, signCount: 2).ConfigureAwait(true);
        fixture.Time.Advance(SensitiveOperationGrant.Lifetime);

        using HttpResponseMessage missing = await TotpFlow.StartAsync(session, grantId: null).ConfigureAwait(true);
        using HttpResponseMessage empty = await TotpFlow.StartAsync(session, Guid.Empty).ConfigureAwait(true);
        using HttpResponseMessage unknown = await TotpFlow.StartAsync(session, Guid.NewGuid()).ConfigureAwait(true);
        using HttpResponseMessage notReady = await TotpFlow.StartAsync(session, pending).ConfigureAwait(true);
        using HttpResponseMessage ofAnotherAccount = await TotpFlow.StartAsync(session, foreign).ConfigureAwait(true);
        using HttpResponseMessage expired = await TotpFlow.StartAsync(session, expiring).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(missing, HttpStatusCode.Forbidden, "grant.required").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(empty, HttpStatusCode.Forbidden, "grant.required").ConfigureAwait(true);
        using JsonDocument third = await ProblemAssert.HoldsAsync(unknown, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        using JsonDocument fourth = await ProblemAssert.HoldsAsync(notReady, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        using JsonDocument fifth = await ProblemAssert.HoldsAsync(ofAnotherAccount, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        using JsonDocument sixth = await ProblemAssert.HoldsAsync(expired, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        Assert.Null(await TotpFlow.RawKeyAsync(fixture, account.AccountId).ConfigureAwait(true));
        Assert.Null(await TotpFlow.RawKeyAsync(fixture, strangerId).ConfigureAwait(true));
    }

    [Fact]
    public async Task StartingAndConfirmingWhenTotpIsAlreadyOnAnswer409()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        string key = await TotpSeed.EnableAsync(api.Services, account.AccountId).ConfigureAwait(true);

        using HttpResponseMessage start = await TotpFlow.StartAsync(session, grantId).ConfigureAwait(true);
        using HttpResponseMessage confirm = await TotpFlow.ConfirmAsync(session, grantId, TotpSeed.CurrentCode(key)).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(start, HttpStatusCode.Conflict, "totp.alreadyEnabled").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(confirm, HttpStatusCode.Conflict, "totp.alreadyEnabled").ConfigureAwait(true);
        Assert.Equal(key, await TotpFlow.KeyAsync(api.Services, account.AccountId).ConfigureAwait(true), StringComparer.Ordinal);
    }

    [Fact]
    public async Task AnAnonymousRequestAndAMissingAntiforgeryTokenAreRejected()
    {
        (IntegrationFixture _, ApiFactory api, SignInAccount account, ApiSession session) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        using ApiSession anonymous = new(api);
        await anonymous.RefreshAntiforgeryAsync().ConfigureAwait(true);

        using HttpResponseMessage start = await TotpFlow.StartAsync(anonymous, Guid.NewGuid()).ConfigureAwait(true);
        using HttpResponseMessage confirm = await TotpFlow.ConfirmAsync(anonymous, Guid.NewGuid(), "123456").ConfigureAwait(true);
        using HttpResponseMessage withoutToken = await session.PostAsync(TotpFlow.EnrollmentPath, new { grantId = Guid.NewGuid() }, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(start, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(confirm, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
        using JsonDocument third = await ProblemAssert.HoldsAsync(withoutToken, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task ACorrectCodeEnablesTotpConsumesTheGrantWritesTheAuditEntryAndKeepsTheSessions()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        using HttpResponseMessage start = await TotpFlow.StartAsync(session, grantId).ConfigureAwait(true);
        string key = (await TotpFlow.KeyAsync(api.Services, account.AccountId).ConfigureAwait(true))!;
        long sessionsBefore = await SessionCountAsync(fixture).ConfigureAwait(true);

        using HttpResponseMessage response = await TotpFlow.ConfirmAsync(session, grantId, TotpSeed.CurrentCode(key)).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True(await TotpFlow.EnabledAsync(fixture, account.AccountId).ConfigureAwait(true));
        Assert.Equal(key, await TotpFlow.KeyAsync(api.Services, account.AccountId).ConfigureAwait(true), StringComparer.Ordinal);
        Assert.Equal(GrantState.Consumed, (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
        Assert.Equal(sessionsBefore, await SessionCountAsync(fixture).ConfigureAwait(true));
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            AuditEntry audit = await platform.AuditEntries.AsNoTracking().SingleAsync(entry => entry.Action == AuditActions.TotpEnabled, TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(account.AccountId, audit.ActorAccountId);
            Assert.Equal(account.AccountId, audit.SubjectId);
            Assert.False(string.IsNullOrEmpty(audit.ClientAddressHash));
        }

        using HttpResponseMessage again = await TotpFlow.ConfirmAsync(session, grantId, TotpSeed.CurrentCode(key)).ConfigureAwait(true);
        using JsonDocument conflict = await ProblemAssert.HoldsAsync(again, HttpStatusCode.Conflict, "totp.alreadyEnabled").ConfigureAwait(true);
    }

    [Fact]
    public async Task AWrongOrMalformedCodeKeepsThePendingKeyAndTheGrantAndACorrectOneStillWorks()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        using HttpResponseMessage start = await TotpFlow.StartAsync(session, grantId).ConfigureAwait(true);
        string key = (await TotpFlow.KeyAsync(api.Services, account.AccountId).ConfigureAwait(true))!;

        using HttpResponseMessage wrong = await TotpFlow.ConfirmAsync(session, grantId, TotpSeed.WrongCode(key)).ConfigureAwait(true);
        using HttpResponseMessage malformed = await TotpFlow.ConfirmAsync(session, grantId, "12ab").ConfigureAwait(true);
        using HttpResponseMessage missingGrant = await TotpFlow.ConfirmAsync(session, grantId: null, TotpSeed.CurrentCode(key)).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(wrong, HttpStatusCode.BadRequest, "totp.codeInvalid").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(malformed, HttpStatusCode.BadRequest, "totp.code.format").ConfigureAwait(true);
        using JsonDocument third = await ProblemAssert.HoldsAsync(missingGrant, HttpStatusCode.Forbidden, "grant.required").ConfigureAwait(true);
        Assert.False(first.RootElement.TryGetProperty("attemptsRemaining", out _));
        Assert.False(await TotpFlow.EnabledAsync(fixture, account.AccountId).ConfigureAwait(true));
        Assert.Equal(key, await TotpFlow.KeyAsync(api.Services, account.AccountId).ConfigureAwait(true), StringComparer.Ordinal);
        Assert.Equal(GrantState.Granted, (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
        using HttpResponseMessage correct = await TotpFlow.ConfirmAsync(session, grantId, TotpSeed.CurrentCode(key)).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.NoContent, correct.StatusCode);
    }

    [Fact]
    public async Task ACodeThatWasAlreadyUsedIsRejectedAndKeepsTheGrant()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        using HttpResponseMessage start = await TotpFlow.StartAsync(session, grantId).ConfigureAwait(true);
        string key = (await TotpFlow.KeyAsync(api.Services, account.AccountId).ConfigureAwait(true))!;
        string code = TotpSeed.CurrentCode(key);
        await ClaimAsync(api.Services, account.AccountId, code).ConfigureAwait(true);

        using HttpResponseMessage response = await TotpFlow.ConfirmAsync(session, grantId, code).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "totp.codeInvalid").ConfigureAwait(true);
        Assert.False(await TotpFlow.EnabledAsync(fixture, account.AccountId).ConfigureAwait(true));
        Assert.Equal(GrantState.Granted, (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task AnExpiredGrantAtConfirmationAnswers403AndDiscardsThePendingKey()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        using HttpResponseMessage start = await TotpFlow.StartAsync(session, grantId).ConfigureAwait(true);
        string key = (await TotpFlow.KeyAsync(api.Services, account.AccountId).ConfigureAwait(true))!;
        fixture.Time.Advance(SensitiveOperationGrant.Lifetime);

        using HttpResponseMessage response = await TotpFlow.ConfirmAsync(session, grantId, TotpSeed.CurrentCode(key)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        Assert.Null(await TotpFlow.RawKeyAsync(fixture, account.AccountId).ConfigureAwait(true));
        Assert.False(await TotpFlow.EnabledAsync(fixture, account.AccountId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnUnknownGrantAtConfirmationKeepsThePendingKey()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        using HttpResponseMessage start = await TotpFlow.StartAsync(session, grantId).ConfigureAwait(true);
        string key = (await TotpFlow.KeyAsync(api.Services, account.AccountId).ConfigureAwait(true))!;

        using HttpResponseMessage response = await TotpFlow.ConfirmAsync(session, Guid.NewGuid(), TotpSeed.CurrentCode(key)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        Assert.Equal(key, await TotpFlow.KeyAsync(api.Services, account.AccountId).ConfigureAwait(true), StringComparer.Ordinal);
    }

    [Fact]
    public async Task EnablingQueuesTheLocalizedNotificationForTheAccount()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        using HttpResponseMessage start = await TotpFlow.StartAsync(session, grantId).ConfigureAwait(true);
        string key = (await TotpFlow.KeyAsync(api.Services, account.AccountId).ConfigureAwait(true))!;
        ConfirmTotpEnrollmentCommand command = new(account.AccountId, grantId, TotpSeed.CurrentCode(key), "203.0.113.9");

        (ConfirmTotpEnrollmentResult result, SendSecurityNotificationEmailCommand? notification) = await PlatformScope.RunAsync(api.Services, async provider =>
            await ConfirmTotpEnrollmentHandler.HandleAsync(
                command,
                provider.GetRequiredService<PlatformDbContext>(),
                provider.GetRequiredService<UserManager<Account>>(),
                provider.GetRequiredService<IUserAuthenticationTokenStore<Account>>(),
                provider.GetRequiredService<TotpCodeVerifier>(),
                provider.GetRequiredService<ClientAddressHasher>(),
                provider.GetRequiredService<TimeProvider>(),
                TestContext.Current.CancellationToken).ConfigureAwait(false)).ConfigureAwait(true);

        Assert.Equal(ConfirmTotpEnrollmentOutcome.Enabled, result.Outcome);
        Assert.Equal(new SendSecurityNotificationEmailCommand(account.AccountId, SecurityNotificationKind.TotpEnabled, fixture.Time.GetUtcNow()), notification);
    }

    [Fact]
    public async Task ThePendingAndTheEnabledKeyAreStoredProtectedAndNeverEqualTheSecret()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        using HttpResponseMessage start = await TotpFlow.StartAsync(session, grantId).ConfigureAwait(true);
        string key = (await TotpFlow.KeyAsync(api.Services, account.AccountId).ConfigureAwait(true))!;

        string pending = (await TotpFlow.RawKeyAsync(fixture, account.AccountId).ConfigureAwait(true))!;
        using HttpResponseMessage confirm = await TotpFlow.ConfirmAsync(session, grantId, TotpSeed.CurrentCode(key)).ConfigureAwait(true);
        string enabled = (await TotpFlow.RawKeyAsync(fixture, account.AccountId).ConfigureAwait(true))!;

        Assert.DoesNotContain(key, pending, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(key, enabled, StringComparison.OrdinalIgnoreCase);
        Assert.NotEqual(key, pending, StringComparer.Ordinal);
    }

    [Fact]
    public async Task ConfirmationsAreLimitedPerAccount()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount account, ApiSession session) = await PrepareAsync().ConfigureAwait(true);
        using IDisposable accountLease = account;
        using IDisposable sessionLease = session;
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        using HttpResponseMessage start = await TotpFlow.StartAsync(session, grantId).ConfigureAwait(true);
        string key = (await TotpFlow.KeyAsync(api.Services, account.AccountId).ConfigureAwait(true))!;

        for (int attempt = 0; attempt < 10; attempt++)
        {
            using HttpResponseMessage allowed = await TotpFlow.ConfirmAsync(session, grantId, TotpSeed.WrongCode(key)).ConfigureAwait(true);
            Assert.Equal(HttpStatusCode.BadRequest, allowed.StatusCode);
        }

        using HttpResponseMessage limited = await TotpFlow.ConfirmAsync(session, grantId, TotpSeed.CurrentCode(key)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(limited, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
        Assert.True(limited.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.False(await TotpFlow.EnabledAsync(fixture, account.AccountId).ConfigureAwait(true));
    }

    private static async Task<(IntegrationFixture Fixture, ApiFactory Api, SignInAccount Account, ApiSession Session)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(false);
        ApiSession session = await SessionSeed.SignedInAsync(api, await SessionSeed.StartAsync(fixture, account.AccountId).ConfigureAwait(false)).ConfigureAwait(false);

        return (fixture, api, account, session);
    }

    private static async Task<string> EmailAsync(IntegrationFixture fixture, Guid accountId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Users.Where(account => account.Id == accountId).Select(account => account.Email!).SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<long> SessionCountAsync(IntegrationFixture fixture)
    {
        return await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, "SELECT count(*) FROM \"DeviceSessions\"", TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task ClaimAsync(IServiceProvider services, Guid accountId, string code)
    {
        TotpVerificationResult result = await PlatformScope.RunAsync(services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();
            Account account = (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;

            return await provider.GetRequiredService<TotpCodeVerifier>().VerifyAsync(account, code, provider.GetRequiredService<TimeProvider>().GetUtcNow(), TestContext.Current.CancellationToken).ConfigureAwait(false);
        }).ConfigureAwait(false);

        Assert.Equal(TotpVerificationResult.Valid, result);
    }
}