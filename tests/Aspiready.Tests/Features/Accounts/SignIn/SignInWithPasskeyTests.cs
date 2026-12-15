using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Passkeys;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Features.Platform.Accounts;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Features.Accounts.SignIn;

[Trait("Category", "Integration")]
public sealed class SignInWithPasskeyTests : IAsyncLifetime
{
    private const string ProbePath = "/api/account/recovery-key/acknowledgment";

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task OptionsCarryNoAllowListAndTheChallengeIsStoredOnlyAsAHash()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = new(api);

        string options = await SignInFlow.CreateOptionsAsync(session).ConfigureAwait(true);
        using JsonDocument document = JsonDocument.Parse(options);
        string challenge = document.RootElement.GetProperty("challenge").GetString()!;

        Assert.False(document.RootElement.TryGetProperty("allowCredentials", out JsonElement allowList) && allowList.GetArrayLength() > 0);
        Assert.Equal("required", document.RootElement.GetProperty("userVerification").GetString());
        Assert.NotNull(session.CookieValue(SignInFlow.PasskeyStateCookie));
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            PasskeyChallenge stored = await platform.PasskeyChallenges.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(TokenHasher.Hash(challenge), stored.ChallengeHash, StringComparer.Ordinal);
            Assert.NotEqual(challenge, stored.ChallengeHash, StringComparer.Ordinal);
            Assert.Equal(PasskeyChallengeKind.SignIn, stored.Kind);
            Assert.Null(stored.GrantId);
            Assert.Equal(fixture.Time.GetUtcNow() + PasskeyChallenges.Lifetime, stored.ExpiresAt);
        }
    }

    [Fact]
    public async Task OptionsWithoutAnAntiforgeryTokenAreRejected()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = new(api);

        using HttpResponseMessage response = await session.PostAsync(SignInFlow.OptionsPath, body: null, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task SigningInWithoutTotpStartsASessionThatTheCookieAuthenticates()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = new(api, clientAddress: "203.0.113.55");

        using HttpResponseMessage response = await SignInFlow.SignInWithAsync(session, account, signCount: 4).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(body.RootElement.GetProperty("totpRequired").GetBoolean());
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        string cookie = session.LastSetCookies.Single(value => value.StartsWith(SignInFlow.SessionCookie + "=", StringComparison.Ordinal));
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("max-age=86400", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(session.LastSetCookies, value => value.StartsWith(ApiSession.AntiforgeryCookie + "=", StringComparison.Ordinal));
        using HttpResponseMessage probe = await session.PostAsync(ProbePath, body: null).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.NoContent, probe.StatusCode);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Core.Features.Accounts.Sessions.DeviceSession stored = await platform.DeviceSessions.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            AuditEntry audit = await platform.AuditEntries.AsNoTracking().SingleAsync(entry => entry.Action == AuditActions.SignedIn, TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(account.AccountId, stored.AccountId);
            Assert.Equal(TokenHasher.Hash(session.CookieValue(SignInFlow.SessionCookie)!), stored.TokenHash, StringComparer.Ordinal);
            Assert.Equal(account.AccountId, audit.ActorAccountId);
            Assert.Equal(stored.Id, audit.SubjectId);
            Assert.False(string.IsNullOrEmpty(audit.ClientAddressHash));
            Assert.DoesNotContain("203.0.113.55", audit.ClientAddressHash, StringComparison.Ordinal);
            Assert.Equal(0, await platform.SignInChallenges.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(audit.OccurredAt, await platform.Users.AsNoTracking().Where(candidate => candidate.Id == account.AccountId).Select(candidate => candidate.LastAccessAt).SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        }

        Assert.Equal(4u, await StoredSignCountAsync(api, account.AccountId).ConfigureAwait(true));
    }

    [Fact]
    public async Task SigningInReturnsTheLanguageAndAppearanceOfTheAccount()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        await AccountPreferencesSeed.SetAsync(fixture, account.AccountId, "pt-BR", AccountAppearance.Dark).ConfigureAwait(true);
        using ApiSession session = new(api);

        using HttpResponseMessage response = await SignInFlow.SignInWithAsync(session, account).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("pt-BR", body.RootElement.GetProperty("language").GetString());
        Assert.Equal("Dark", body.RootElement.GetProperty("appearance").GetString());
    }

    [Fact]
    public async Task ASingleLanguageInstallationReturnsTheConfiguredLanguage()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        await AccountPreferencesSeed.SetAsync(fixture, account.AccountId, "pt-BR", AccountAppearance.Light).ConfigureAwait(true);
        ApiFactory single = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["Localization:Mode"] = "single", ["Localization:Language"] = "es" });
        await using (single.ConfigureAwait(true))
        {
            using ApiSession session = new(single);

            using HttpResponseMessage response = await SignInFlow.SignInWithAsync(session, account).ConfigureAwait(true);
            using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("es", body.RootElement.GetProperty("language").GetString());
            Assert.Equal("Light", body.RootElement.GetProperty("appearance").GetString());
        }
    }

    [Fact]
    public async Task SigningInWithTotpCreatesAChallengeAndNoSession()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        _ = await TotpSeed.EnableAsync(api.Services, account.AccountId).ConfigureAwait(true);
        using ApiSession session = new(api);

        using HttpResponseMessage response = await SignInFlow.SignInWithAsync(session, account).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(body.RootElement.GetProperty("totpRequired").GetBoolean());
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("language").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("appearance").ValueKind);
        Assert.Null(session.CookieValue(SignInFlow.SessionCookie));
        string cookie = session.LastSetCookies.Single(value => value.StartsWith(SignInFlow.ChallengeCookie + "=", StringComparison.Ordinal));
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("max-age=300", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(account.AccountId.ToString(), session.CookieValue(SignInFlow.ChallengeCookie), StringComparison.OrdinalIgnoreCase);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Core.Features.Accounts.SignIn.SignInChallenge challenge = await platform.SignInChallenges.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(account.AccountId, challenge.AccountId);
            Assert.Equal(fixture.Time.GetUtcNow() + TimeSpan.FromMinutes(5), challenge.ExpiresAt);
            Assert.Equal(0, challenge.FailedAttempts);
            Assert.Equal(0, await platform.DeviceSessions.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(0, await platform.AuditEntries.CountAsync(entry => entry.Action == AuditActions.SignedIn, TestContext.Current.CancellationToken).ConfigureAwait(true));
        }

        using HttpResponseMessage probe = await session.PostAsync(ProbePath, body: null).ConfigureAwait(true);
        _ = await ProblemAssert.HoldsAsync(probe, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    [Fact]
    public async Task ABlockedAccountThroughThePlatformGetsTheSameRefusalAsAnUnknownCredential()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using SoftwareAuthenticator stranger = new();
        string accountHandle = account.AccountId.ToString();
        using SeededAccount administrator = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api).ConfigureAwait(true);
        string unknown = await FailureAsync(api, options => stranger.Get(options, accountHandle)).ConfigureAwait(true);

        await PlatformAccountChangeSupport.BlockThroughThePlatformAsync(fixture, administrator, account.AccountId).ConfigureAwait(true);
        string blocked = await FailureAsync(api, options => account.Authenticator.Get(options, accountHandle)).ConfigureAwait(true);

        Assert.Equal(unknown, blocked);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(0, await platform.DeviceSessions.CountAsync(session => session.AccountId == account.AccountId, TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task EveryFailureAnswersTheSameProblemAndCreatesNothing()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using SoftwareAuthenticator stranger = new();
        string accountHandle = account.AccountId.ToString();
        List<string> bodies = [];

        bodies.Add(await FailureAsync(api, options => stranger.Get(options, accountHandle)).ConfigureAwait(true));
        bodies.Add(await FailureAsync(api, options => account.Authenticator.Get(options, accountHandle, userVerifiedOverride: false)).ConfigureAwait(true));
        bodies.Add(await FailureAsync(api, options => account.Authenticator.Get(options, accountHandle, originOverride: "https://evil.example")).ConfigureAwait(true));
        bodies.Add(await FailureAsync(api, options => account.Authenticator.Get(options, Guid.NewGuid().ToString())).ConfigureAwait(true));
        bodies.Add(await FailureAsync(api, _ => "not a credential").ConfigureAwait(true));
        bodies.Add(await FailureAsync(api, _ => JsonSerializer.Serialize(new { id = "x" })).ConfigureAwait(true));

        await SetAccountAsync(fixture, setters => setters.SetProperty(candidate => candidate.Status, AccountStatus.Blocked)).ConfigureAwait(true);
        bodies.Add(await FailureAsync(api, options => account.Authenticator.Get(options, accountHandle)).ConfigureAwait(true));
        const bool unconfirmed = false;
        await SetAccountAsync(fixture, setters => setters.SetProperty(candidate => candidate.Status, AccountStatus.Active).SetProperty(candidate => candidate.EmailConfirmed, unconfirmed)).ConfigureAwait(true);
        bodies.Add(await FailureAsync(api, options => account.Authenticator.Get(options, accountHandle)).ConfigureAwait(true));

        _ = Assert.Single(bodies.Distinct(StringComparer.Ordinal));
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(0, await platform.DeviceSessions.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(0, await platform.SignInChallenges.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task ACapturedAssertionWithAZeroSignCountCannotBeReplayed()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession first = new(api);
        string options = await SignInFlow.CreateOptionsAsync(first).ConfigureAwait(true);
        string stateCookie = first.CookieValue(SignInFlow.PasskeyStateCookie)!;
        string credential = account.Authenticator.Get(options, account.AccountId.ToString(), signCount: 0);

        using HttpResponseMessage original = await SignInFlow.SignInAsync(first, credential).ConfigureAwait(true);
        using ApiSession attacker = new(api);
        await attacker.RefreshAntiforgeryAsync().ConfigureAwait(true);
        attacker.AddCookie(SignInFlow.PasskeyStateCookie, stateCookie);
        using HttpResponseMessage replay = await SignInFlow.SignInAsync(attacker, credential).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, original.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(replay, HttpStatusCode.BadRequest, "signIn.failed").ConfigureAwait(true);
        Assert.Null(attacker.CookieValue(SignInFlow.SessionCookie));
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(1, await platform.DeviceSessions.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task AnAssertionForChallengesThatWereNeverStoredIsRefused()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = new(api);
        string options = await SignInFlow.CreateOptionsAsync(session).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            _ = await platform.PasskeyChallenges.ExecuteDeleteAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        using HttpResponseMessage response = await SignInFlow.SignInAsync(session, account.Authenticator.Get(options, account.AccountId.ToString())).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "signIn.failed").ConfigureAwait(true);
    }

    [Fact]
    public async Task EachSignInIssuesANewCookieValueAndEndsTheSessionTheRequestCarried()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage first = await SignInFlow.SignInWithAsync(session, account).ConfigureAwait(true);
        string firstValue = session.CookieValue(SignInFlow.SessionCookie)!;

        using HttpResponseMessage second = await SignInFlow.SignInWithAsync(session, account, signCount: 2).ConfigureAwait(true);
        string secondValue = session.CookieValue(SignInFlow.SessionCookie)!;

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.NotEqual(firstValue, secondValue, StringComparer.Ordinal);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            string[] hashes = await platform.DeviceSessions.Select(stored => stored.TokenHash).ToArrayAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            string[] expected = [TokenHasher.Hash(secondValue)];

            Assert.Equal(expected, hashes, StringComparer.Ordinal);
            Assert.Equal(2, await platform.AuditEntries.CountAsync(entry => entry.Action == AuditActions.SignedIn, TestContext.Current.CancellationToken).ConfigureAwait(true));
        }

        using ApiSession stale = new(api);
        stale.AddCookie(SignInFlow.SessionCookie, firstValue);
        await stale.RefreshAntiforgeryAsync().ConfigureAwait(true);
        using HttpResponseMessage staleProbe = await stale.PostAsync(ProbePath, body: null).ConfigureAwait(true);
        _ = await ProblemAssert.HoldsAsync(staleProbe, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    [Fact]
    public async Task ThePartialSignInCookieNeverAuthenticatesAnotherEndpoint()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        _ = await TotpSeed.EnableAsync(api.Services, account.AccountId).ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage response = await SignInFlow.SignInWithAsync(session, account).ConfigureAwait(true);
        await session.RefreshAntiforgeryAsync().ConfigureAwait(true);

        using HttpResponseMessage probe = await session.PostAsync(ProbePath, body: null).ConfigureAwait(true);

        Assert.NotNull(session.CookieValue(SignInFlow.ChallengeCookie));
        _ = await ProblemAssert.HoldsAsync(probe, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    [Fact]
    public async Task LogsNeverHoldTheCredentialTheChallengeOrTheSessionValue()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using ApiSession session = new(api);
        string options = await SignInFlow.CreateOptionsAsync(session).ConfigureAwait(true);
        using JsonDocument document = JsonDocument.Parse(options);
        string challenge = document.RootElement.GetProperty("challenge").GetString()!;

        using HttpResponseMessage response = await SignInFlow.SignInAsync(session, account.Authenticator.Get(options, account.AccountId.ToString())).ConfigureAwait(true);
        string sessionValue = session.CookieValue(SignInFlow.SessionCookie)!;

        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(challenge, StringComparison.Ordinal) || message.Contains(sessionValue, StringComparison.Ordinal) || message.Contains(InvitationSeed.DefaultEmail, StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<(IntegrationFixture Fixture, ApiFactory Api)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);

        return (fixture, api);
    }

    private static async Task<string> FailureAsync(ApiFactory api, Func<string, string> credentialFor)
    {
        using ApiSession session = new(api);
        string options = await SignInFlow.CreateOptionsAsync(session).ConfigureAwait(false);

        using HttpResponseMessage response = await SignInFlow.SignInAsync(session, credentialFor(options)).ConfigureAwait(false);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "signIn.failed").ConfigureAwait(false);

        Assert.Null(session.CookieValue(SignInFlow.SessionCookie));
        Assert.Null(session.CookieValue(SignInFlow.ChallengeCookie));

        return await ProblemAssert.BodyWithoutTraceAsync(response).ConfigureAwait(false);
    }

    private static async Task SetAccountAsync(IntegrationFixture fixture, Action<Microsoft.EntityFrameworkCore.Query.UpdateSettersBuilder<Account>> setters)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = await platform.Users.ExecuteUpdateAsync(setters, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<uint> StoredSignCountAsync(ApiFactory api, Guid accountId)
    {
        return await PlatformScope.RunAsync(api.Services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();
            Account account = (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;

            return (await users.GetPasskeysAsync(account).ConfigureAwait(false)).Single().SignCount;
        }).ConfigureAwait(false);
    }
}