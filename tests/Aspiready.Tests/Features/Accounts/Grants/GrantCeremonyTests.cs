using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Accounts.Passkeys;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Grants;

[Trait("Category", "Integration")]
public sealed class GrantCeremonyTests : IAsyncLifetime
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
    public async Task BeginningAGrantStoresItPendingBoundToTheAccountAndRestrictsTheOptionsToItsPasskeys()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(fixture, api, account).ConfigureAwait(true);

        using HttpResponseMessage response = await GrantFlow.BeginAsync(session, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        Guid grantId = body.RootElement.GetProperty("grantId").GetGuid();
        JsonElement options = body.RootElement.GetProperty("passkeyOptions");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal("required", options.GetProperty("userVerification").GetString());
        Assert.Equal([Base64Url(account.Authenticator.CredentialId)], options.GetProperty("allowCredentials").EnumerateArray().Select(entry => entry.GetProperty("id").GetString()).ToArray());
        SensitiveOperationGrant grant = await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true);
        Assert.Equal(account.AccountId, grant.AccountId);
        Assert.Equal(SensitiveOperations.TotpEnable, grant.Action);
        Assert.Equal(account.AccountId.ToString(), grant.ResourceId);
        Assert.Null(grant.OrganizationId);
        Assert.Equal(GrantState.Pending, grant.State);
        Assert.Equal(fixture.Time.GetUtcNow() + TimeSpan.FromMinutes(5), grant.ExpiresAt);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            PasskeyChallenge challenge = await platform.PasskeyChallenges.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(PasskeyChallengeKind.Grant, challenge.Kind);
            Assert.Equal(grantId, challenge.GrantId);
            Assert.Equal(TokenHasher.Hash(options.GetProperty("challenge").GetString()!), challenge.ChallengeHash, StringComparer.Ordinal);
        }
    }

    [Fact]
    public async Task AnUnknownActionAndATooLongResourceAreRejectedAndNothingIsStored()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(fixture, api, account).ConfigureAwait(true);

        using HttpResponseMessage unknown = await GrantFlow.BeginAsync(session, "recovery-key.rotate").ConfigureAwait(true);
        using HttpResponseMessage tooLong = await GrantFlow.BeginAsync(session, SensitiveOperations.TotpEnable, new string('r', 129)).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(unknown, HttpStatusCode.BadRequest, "validation.failed").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(tooLong, HttpStatusCode.BadRequest, "validation.failed").ConfigureAwait(true);
        Assert.Equal(0L, await CountAsync(fixture, "SensitiveOperationGrants").ConfigureAwait(true));
        Assert.Equal(0L, await CountAsync(fixture, "PasskeyChallenges").ConfigureAwait(true));
    }

    [Fact]
    public async Task ThePreconditionsAnswer409ForEnablingWhenOnAndDisablingWhenOff()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(fixture, api, account).ConfigureAwait(true);

        using HttpResponseMessage disableWhenOff = await GrantFlow.BeginAsync(session, SensitiveOperations.TotpDisable).ConfigureAwait(true);
        _ = await TotpSeed.EnableAsync(api.Services, account.AccountId).ConfigureAwait(true);
        using HttpResponseMessage enableWhenOn = await GrantFlow.BeginAsync(session, SensitiveOperations.TotpEnable).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(disableWhenOff, HttpStatusCode.Conflict, "totp.notEnabled").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(enableWhenOn, HttpStatusCode.Conflict, "totp.alreadyEnabled").ConfigureAwait(true);
        Assert.Equal(0L, await CountAsync(fixture, "SensitiveOperationGrants").ConfigureAwait(true));
    }

    [Fact]
    public async Task AnAnonymousRequestAndAMissingAntiforgeryTokenAreRejected()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession anonymous = new(api);
        await anonymous.RefreshAntiforgeryAsync().ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(fixture, api, account).ConfigureAwait(true);

        using HttpResponseMessage withoutSession = await GrantFlow.BeginAsync(anonymous, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        using HttpResponseMessage withoutToken = await session.PostAsync(GrantFlow.GrantsPath, new { action = SensitiveOperations.TotpEnable }, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(withoutSession, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(withoutToken, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task APasskeyWithoutTotpGrantsTheOperationAuditsItAndStoresTheSignCount()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(fixture, api, account).ConfigureAwait(true);
        (Guid grantId, string options) = await GrantFlow.BeginSucceededAsync(session, SensitiveOperations.TotpEnable).ConfigureAwait(true);

        using HttpResponseMessage response = await GrantFlow.PasskeyAsync(session, grantId, account.Authenticator.Get(options, account.AccountId.ToString(), signCount: 9)).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(body.RootElement.GetProperty("totpRequired").GetBoolean());
        Assert.Equal(GrantState.Granted, (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
        Assert.Equal(0L, await CountAsync(fixture, "PasskeyChallenges").ConfigureAwait(true));
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            AuditEntry audit = await platform.AuditEntries.AsNoTracking().SingleAsync(entry => entry.Action == AuditActions.SensitiveOperationGranted, TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(account.AccountId, audit.ActorAccountId);
            Assert.Equal(grantId, audit.SubjectId);
            Assert.False(string.IsNullOrEmpty(audit.ClientAddressHash));
        }
    }

    [Fact]
    public async Task WithTotpThePasskeyOnlyAdvancesTheGrantAndTheCodeFinishesIt()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(fixture, api, account).ConfigureAwait(true);
        string key = await TotpSeed.EnableAsync(api.Services, account.AccountId).ConfigureAwait(true);
        (Guid grantId, string options) = await GrantFlow.BeginSucceededAsync(session, SensitiveOperations.TotpDisable).ConfigureAwait(true);
        using HttpResponseMessage early = await GrantFlow.CodeAsync(session, grantId, TotpSeed.CurrentCode(key)).ConfigureAwait(true);

        using HttpResponseMessage passkey = await GrantFlow.PasskeyAsync(session, grantId, account.Authenticator.Get(options, account.AccountId.ToString())).ConfigureAwait(true);
        using JsonDocument step = JsonDocument.Parse(await passkey.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        GrantState afterPasskey = (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true)).State;
        long auditsAfterPasskey = await AuditCountAsync(fixture).ConfigureAwait(true);
        using HttpResponseMessage code = await GrantFlow.CodeAsync(session, grantId, TotpSeed.CurrentCode(key)).ConfigureAwait(true);

        using JsonDocument earlyProblem = await ProblemAssert.HoldsAsync(early, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        Assert.True(step.RootElement.GetProperty("totpRequired").GetBoolean());
        Assert.Equal(GrantState.PasskeyVerified, afterPasskey);
        Assert.Equal(0L, auditsAfterPasskey);
        Assert.Equal(HttpStatusCode.NoContent, code.StatusCode);
        Assert.Equal(GrantState.Granted, (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
        Assert.Equal(1L, await AuditCountAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task WrongCodesCountAttemptsAndTheFifthFailsTheGrant()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(fixture, api, account).ConfigureAwait(true);
        string key = await TotpSeed.EnableAsync(api.Services, account.AccountId).ConfigureAwait(true);
        Guid grantId = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.TotpDisable).ConfigureAwait(true);
        List<int> remaining = [];

        for (int attempt = 0; attempt < 5; attempt++)
        {
            using HttpResponseMessage response = await GrantFlow.CodeAsync(session, grantId, TotpSeed.WrongCode(key)).ConfigureAwait(true);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "totp.codeInvalid").ConfigureAwait(true);
            remaining.Add(problem.RootElement.GetProperty("attemptsRemaining").GetInt32());
        }

        using HttpResponseMessage afterwards = await GrantFlow.CodeAsync(session, grantId, TotpSeed.CurrentCode(key)).ConfigureAwait(true);

        Assert.Equal([4, 3, 2, 1, 0], remaining);
        using JsonDocument gone = await ProblemAssert.HoldsAsync(afterwards, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        Assert.Equal(GrantState.Failed, (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task AMalformedCodeIsRejectedWithoutCountingAndAReusedCodeCounts()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(fixture, api, account).ConfigureAwait(true);
        string key = await TotpSeed.EnableAsync(api.Services, account.AccountId).ConfigureAwait(true);
        Guid first = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.TotpDisable).ConfigureAwait(true);
        string code = TotpSeed.CurrentCode(key);
        using HttpResponseMessage accepted = await GrantFlow.CodeAsync(session, first, code).ConfigureAwait(true);
        Guid second = await GrantFlow.GrantedAsync(fixture, session, account, SensitiveOperations.TotpDisable, signCount: 2).ConfigureAwait(true);

        using HttpResponseMessage malformed = await GrantFlow.CodeAsync(session, second, "12345").ConfigureAwait(true);
        using HttpResponseMessage replay = await GrantFlow.CodeAsync(session, second, code).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
        using JsonDocument format = await ProblemAssert.HoldsAsync(malformed, HttpStatusCode.BadRequest, "totp.code.format").ConfigureAwait(true);
        using JsonDocument reused = await ProblemAssert.HoldsAsync(replay, HttpStatusCode.BadRequest, "totp.codeInvalid").ConfigureAwait(true);
        Assert.Equal(4, reused.RootElement.GetProperty("attemptsRemaining").GetInt32());
    }

    [Fact]
    public async Task APasskeyOfAnotherAccountFailsTheGrant()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        (Guid strangerId, SoftwareAuthenticator stranger) = await GrantFlow.CreateStrangerAsync(api.Services).ConfigureAwait(true);
        using SoftwareAuthenticator _ = stranger;
        using ApiSession session = await SignedInAsync(fixture, api, account).ConfigureAwait(true);
        (Guid grantId, string options) = await GrantFlow.BeginSucceededAsync(session, SensitiveOperations.TotpEnable).ConfigureAwait(true);

        using HttpResponseMessage response = await GrantFlow.PasskeyAsync(session, grantId, stranger.Get(options, strangerId.ToString())).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "grant.ceremonyFailed").ConfigureAwait(true);
        Assert.Equal(GrantState.Failed, (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task APasskeyOfTheAccountClaimingAnotherUserHandleFailsTheGrant()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(fixture, api, account).ConfigureAwait(true);
        (Guid grantId, string options) = await GrantFlow.BeginSucceededAsync(session, SensitiveOperations.TotpEnable).ConfigureAwait(true);

        using HttpResponseMessage response = await GrantFlow.PasskeyAsync(session, grantId, account.Authenticator.Get(options, Guid.NewGuid().ToString())).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "grant.ceremonyFailed").ConfigureAwait(true);
        Assert.Equal(GrantState.Failed, (await GrantFlow.LoadAsync(fixture, grantId).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task AnAssertionWithoutUserVerificationAndAGarbageCredentialFailTheirGrants()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(fixture, api, account).ConfigureAwait(true);
        (Guid unverifiedGrant, string unverifiedOptions) = await GrantFlow.BeginSucceededAsync(session, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        using HttpResponseMessage unverified = await GrantFlow.PasskeyAsync(session, unverifiedGrant, account.Authenticator.Get(unverifiedOptions, account.AccountId.ToString(), userVerifiedOverride: false)).ConfigureAwait(true);
        (Guid garbageGrant, _) = await GrantFlow.BeginSucceededAsync(session, SensitiveOperations.TotpEnable).ConfigureAwait(true);

        using HttpResponseMessage garbage = await GrantFlow.PasskeyAsync(session, garbageGrant, "not a credential").ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(unverified, HttpStatusCode.BadRequest, "grant.ceremonyFailed").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(garbage, HttpStatusCode.BadRequest, "grant.ceremonyFailed").ConfigureAwait(true);
        Assert.Equal(GrantState.Failed, (await GrantFlow.LoadAsync(fixture, unverifiedGrant).ConfigureAwait(true)).State);
        Assert.Equal(GrantState.Failed, (await GrantFlow.LoadAsync(fixture, garbageGrant).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task ACapturedAssertionWithAZeroSignCountCannotBeReplayedOnAnotherGrantOrAgain()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(fixture, api, account).ConfigureAwait(true);
        (Guid firstGrant, string firstOptions) = await GrantFlow.BeginSucceededAsync(session, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        string firstState = session.CookieValue(SignInFlow.PasskeyStateCookie)!;
        string credential = account.Authenticator.Get(firstOptions, account.AccountId.ToString(), signCount: 0);
        using HttpResponseMessage original = await GrantFlow.PasskeyAsync(session, firstGrant, credential).ConfigureAwait(true);
        (Guid secondGrant, _) = await GrantFlow.BeginSucceededAsync(session, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        session.AddCookie(SignInFlow.PasskeyStateCookie, firstState);

        using HttpResponseMessage onAnotherGrant = await GrantFlow.PasskeyAsync(session, secondGrant, credential).ConfigureAwait(true);
        using HttpResponseMessage again = await GrantFlow.PasskeyAsync(session, firstGrant, credential).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, original.StatusCode);
        using JsonDocument first = await ProblemAssert.HoldsAsync(onAnotherGrant, HttpStatusCode.BadRequest, "grant.ceremonyFailed").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(again, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        Assert.Equal(GrantState.Granted, (await GrantFlow.LoadAsync(fixture, firstGrant).ConfigureAwait(true)).State);
        Assert.Equal(GrantState.Failed, (await GrantFlow.LoadAsync(fixture, secondGrant).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task AnAssertionForTheChallengeOfOneGrantCannotCompleteAnother()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(fixture, api, account).ConfigureAwait(true);
        (Guid firstGrant, _) = await GrantFlow.BeginSucceededAsync(session, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        (Guid secondGrant, string secondOptions) = await GrantFlow.BeginSucceededAsync(session, SensitiveOperations.TotpEnable).ConfigureAwait(true);

        using HttpResponseMessage response = await GrantFlow.PasskeyAsync(session, firstGrant, account.Authenticator.Get(secondOptions, account.AccountId.ToString())).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "grant.ceremonyFailed").ConfigureAwait(true);
        Assert.Equal(GrantState.Failed, (await GrantFlow.LoadAsync(fixture, firstGrant).ConfigureAwait(true)).State);
        Assert.Equal(GrantState.Pending, (await GrantFlow.LoadAsync(fixture, secondGrant).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task AGrantOfAnotherAccountAnUnknownGrantAndAnExpiredGrantAreAllInvalid()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        Guid strangerId = await PlatformScope.CreateAccountAsync(api.Services, "grant-stranger@example.test").ConfigureAwait(true);
        StartedDeviceSession strangerSession = await SessionSeed.StartAsync(fixture, strangerId).ConfigureAwait(true);
        using ApiSession stranger = await SessionSeed.SignedInAsync(api, strangerSession).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(fixture, api, account).ConfigureAwait(true);
        (Guid foreignGrant, _) = await GrantFlow.BeginSucceededAsync(stranger, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        (Guid expiring, string options) = await GrantFlow.BeginSucceededAsync(session, SensitiveOperations.TotpEnable).ConfigureAwait(true);
        string credential = account.Authenticator.Get(options, account.AccountId.ToString());

        using HttpResponseMessage ofAnotherAccount = await GrantFlow.PasskeyAsync(session, foreignGrant, credential).ConfigureAwait(true);
        using HttpResponseMessage unknown = await GrantFlow.PasskeyAsync(session, Guid.NewGuid(), credential).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(5));
        using HttpResponseMessage expired = await GrantFlow.PasskeyAsync(session, expiring, credential).ConfigureAwait(true);
        using HttpResponseMessage codeOnForeign = await GrantFlow.CodeAsync(session, foreignGrant, "123456").ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(ofAnotherAccount, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(unknown, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        using JsonDocument third = await ProblemAssert.HoldsAsync(expired, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        using JsonDocument fourth = await ProblemAssert.HoldsAsync(codeOnForeign, HttpStatusCode.Forbidden, "grant.invalid").ConfigureAwait(true);
        Assert.Equal(GrantState.Pending, (await GrantFlow.LoadAsync(fixture, foreignGrant).ConfigureAwait(true)).State);
    }

    [Theory]
    [InlineData("platformAdministrator.grant")]
    [InlineData("platformAdministrator.revoke")]
    public async Task APlatformAdministratorGrantIsStoredBoundToTheCanonicalTargetId(string action)
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(fixture, api, account).ConfigureAwait(true);
        Guid target = Guid.NewGuid();

        using HttpResponseMessage response = await GrantFlow.BeginAsync(session, action, target.ToString("N")).ConfigureAwait(true);
        using JsonDocument rejected = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "validation.failed").ConfigureAwait(true);
        using HttpResponseMessage valid = await GrantFlow.BeginAsync(session, action, target.ToString("D")).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await valid.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        SensitiveOperationGrant grant = await GrantFlow.LoadAsync(fixture, body.RootElement.GetProperty("grantId").GetGuid()).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.Created, valid.StatusCode);
        Assert.Equal(target.ToString("D"), grant.ResourceId);
        Assert.Equal(action, grant.Action);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task APlatformAdministratorGrantNeedsAGuidResource(string? resourceId)
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(fixture, api, account).ConfigureAwait(true);

        using HttpResponseMessage response = await GrantFlow.BeginAsync(session, SensitiveOperations.PlatformAdministratorGrant, resourceId).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "validation.failed").ConfigureAwait(true);
        Assert.Equal(0, await CountAsync(fixture, "SensitiveOperationGrants").ConfigureAwait(true));
    }

    [Theory]
    [InlineData("platformAdministrator.grant")]
    [InlineData("platformAdministrator.revoke")]
    public async Task APlatformAdministratorGrantIsForbiddenToAnAccountThatIsNotOne(string action)
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        Guid plainId = await PlatformScope.CreateAccountAsync(api.Services, "plain-grant@example.test").ConfigureAwait(true);
        StartedDeviceSession started = await SessionSeed.StartAsync(fixture, plainId).ConfigureAwait(true);
        using ApiSession plain = await SessionSeed.SignedInAsync(api, started).ConfigureAwait(true);

        using HttpResponseMessage response = await GrantFlow.BeginAsync(plain, action, Guid.NewGuid().ToString("D")).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        Assert.Equal(0, await CountAsync(fixture, "SensitiveOperationGrants").ConfigureAwait(true));
    }

    [Fact]
    public async Task GrantCeremoniesAreLimitedPerAccount()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(fixture, api, account).ConfigureAwait(true);

        for (int attempt = 0; attempt < 20; attempt++)
        {
            using HttpResponseMessage allowed = await GrantFlow.BeginAsync(session, SensitiveOperations.TotpEnable).ConfigureAwait(true);
            Assert.Equal(HttpStatusCode.Created, allowed.StatusCode);
        }

        using HttpResponseMessage limited = await GrantFlow.BeginAsync(session, SensitiveOperations.TotpEnable).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(limited, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
        Assert.True(limited.Headers.RetryAfter?.Delta > TimeSpan.Zero);
    }

    [Fact]
    public async Task LogsAndAuditNeverHoldTheCredentialTheChallengeOrTheCode()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(fixture, api, account).ConfigureAwait(true);
        string key = await TotpSeed.EnableAsync(api.Services, account.AccountId).ConfigureAwait(true);
        (Guid grantId, string options) = await GrantFlow.BeginSucceededAsync(session, SensitiveOperations.TotpDisable).ConfigureAwait(true);
        using JsonDocument document = JsonDocument.Parse(options);
        string challenge = document.RootElement.GetProperty("challenge").GetString()!;
        string credential = account.Authenticator.Get(options, account.AccountId.ToString());
        string code = TotpSeed.CurrentCode(key);

        using HttpResponseMessage passkey = await GrantFlow.PasskeyAsync(session, grantId, credential).ConfigureAwait(true);
        using HttpResponseMessage response = await GrantFlow.CodeAsync(session, grantId, code).ConfigureAwait(true);

        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(challenge, StringComparison.Ordinal) || message.Contains(credential, StringComparison.Ordinal) || message.Contains(code, StringComparison.Ordinal) || message.Contains(key, StringComparison.Ordinal));
    }

    private static string Base64Url(byte[] value)
    {
        return Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private static async Task<(IntegrationFixture Fixture, ApiFactory Api)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);

        return (fixture, api);
    }

    private static async Task<ApiSession> SignedInAsync(IntegrationFixture fixture, ApiFactory api, SignInAccount account)
    {
        StartedDeviceSession started = await SessionSeed.StartAsync(fixture, account.AccountId).ConfigureAwait(false);

        return await SessionSeed.SignedInAsync(api, started).ConfigureAwait(false);
    }

    private static async Task<long> CountAsync(IntegrationFixture fixture, string table)
    {
        return await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, $"SELECT count(*) FROM \"{table}\"", TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task<long> AuditCountAsync(IntegrationFixture fixture)
    {
        return await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, $"SELECT count(*) FROM \"AuditEntries\" WHERE \"Action\" = '{AuditActions.SensitiveOperationGranted}'", TestContext.Current.CancellationToken).ConfigureAwait(false);
    }
}