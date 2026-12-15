using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.SignIn;

[Trait("Category", "Integration")]
public sealed class VerifySignInCodeTests : IAsyncLifetime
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
    public async Task ACorrectCodeCreatesTheSessionAndConsumesTheChallenge()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount signInAccount, string key) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = signInAccount;
        using ApiSession session = await SignInFlow.StartChallengeAsync(api, account).ConfigureAwait(true);
        string code = TotpSeed.CurrentCode(key);

        using HttpResponseMessage response = await SignInFlow.PostCodeAsync(session, code).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        string sessionCookie = session.LastSetCookies.Single(value => value.StartsWith(SignInFlow.SessionCookie + "=", StringComparison.Ordinal));
        Assert.Contains("httponly", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(session.LastSetCookies, value => value.StartsWith(SignInFlow.ChallengeCookie + "=;", StringComparison.Ordinal));
        Assert.Contains(session.LastSetCookies, value => value.StartsWith(ApiSession.AntiforgeryCookie + "=", StringComparison.Ordinal));
        using HttpResponseMessage probe = await session.PostAsync(ProbePath, body: null).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.NoContent, probe.StatusCode);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(0, await platform.SignInChallenges.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(TokenHasher.Hash(session.CookieValue(SignInFlow.SessionCookie)!), await platform.DeviceSessions.Select(stored => stored.TokenHash).SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true), StringComparer.Ordinal);
            Assert.Equal(account.AccountId, (await platform.AuditEntries.SingleAsync(entry => entry.Action == AuditActions.SignedIn, TestContext.Current.CancellationToken).ConfigureAwait(true)).ActorAccountId);
            Assert.Equal(TokenHasher.Hash(code), await platform.TotpCodeUses.Select(use => use.CodeHash).SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true), StringComparer.Ordinal);
        }
    }

    [Fact]
    public async Task AWrongCodeCountsAnAttemptAndTheChallengeReportsWhatIsLeft()
    {
        (_, ApiFactory api, SignInAccount signInAccount, string key) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = signInAccount;
        using ApiSession session = await SignInFlow.StartChallengeAsync(api, account).ConfigureAwait(true);

        using HttpResponseMessage first = await SignInFlow.PostCodeAsync(session, TotpSeed.WrongCode(key)).ConfigureAwait(true);
        using HttpResponseMessage second = await SignInFlow.PostCodeAsync(session, TotpSeed.WrongCode(key)).ConfigureAwait(true);
        using HttpResponseMessage challenge = await session.GetAsync(SignInFlow.ChallengePath).ConfigureAwait(true);

        using JsonDocument firstProblem = await ProblemAssert.HoldsAsync(first, HttpStatusCode.BadRequest, "totp.codeInvalid").ConfigureAwait(true);
        using JsonDocument secondProblem = await ProblemAssert.HoldsAsync(second, HttpStatusCode.BadRequest, "totp.codeInvalid").ConfigureAwait(true);
        using JsonDocument state = JsonDocument.Parse(await challenge.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Equal(4, firstProblem.RootElement.GetProperty("attemptsRemaining").GetInt32());
        Assert.Equal(3, secondProblem.RootElement.GetProperty("attemptsRemaining").GetInt32());
        Assert.Equal(3, state.RootElement.GetProperty("attemptsRemaining").GetInt32());
        Assert.Null(session.CookieValue(SignInFlow.SessionCookie));
    }

    [Fact]
    public async Task TheFifthWrongCodeDiscardsTheChallengeAndTheCookie()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount signInAccount, string key) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = signInAccount;
        using ApiSession session = await SignInFlow.StartChallengeAsync(api, account).ConfigureAwait(true);
        int lastRemaining = -1;

        for (int attempt = 0; attempt < 5; attempt++)
        {
            using HttpResponseMessage response = await SignInFlow.PostCodeAsync(session, TotpSeed.WrongCode(key)).ConfigureAwait(true);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "totp.codeInvalid").ConfigureAwait(true);
            lastRemaining = problem.RootElement.GetProperty("attemptsRemaining").GetInt32();
        }

        using HttpResponseMessage afterwards = await SignInFlow.PostCodeAsync(session, TotpSeed.CurrentCode(key)).ConfigureAwait(true);

        Assert.Equal(0, lastRemaining);
        using JsonDocument gone = await ProblemAssert.HoldsAsync(afterwards, HttpStatusCode.BadRequest, "signIn.challengeInvalid").ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(0, await platform.SignInChallenges.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(0, await platform.DeviceSessions.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task ACorrectCodeReturnsTheLanguageAndAppearanceOfTheAccount()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount signInAccount, string key) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = signInAccount;
        await AccountPreferencesSeed.SetAsync(fixture, account.AccountId, "es", AccountAppearance.Dark).ConfigureAwait(true);
        using ApiSession session = await SignInFlow.StartChallengeAsync(api, account).ConfigureAwait(true);

        using HttpResponseMessage response = await SignInFlow.PostCodeAsync(session, TotpSeed.CurrentCode(key)).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("es", body.RootElement.GetProperty("language").GetString());
        Assert.Equal("Dark", body.RootElement.GetProperty("appearance").GetString());
    }

    [Fact]
    public async Task ASingleLanguageInstallationReturnsTheConfiguredLanguage()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory single = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["Localization:Mode"] = "single", ["Localization:Language"] = "es" });
        await using (single.ConfigureAwait(true))
        {
            using SignInAccount account = await SignInAccount.CreateAsync(fixture, single).ConfigureAwait(true);
            string key = await TotpSeed.EnableAsync(single.Services, account.AccountId).ConfigureAwait(true);
            await AccountPreferencesSeed.SetAsync(fixture, account.AccountId, "pt-BR", AccountAppearance.Light).ConfigureAwait(true);
            using ApiSession session = await SignInFlow.StartChallengeAsync(single, account).ConfigureAwait(true);

            using HttpResponseMessage response = await SignInFlow.PostCodeAsync(session, TotpSeed.CurrentCode(key)).ConfigureAwait(true);
            using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("es", body.RootElement.GetProperty("language").GetString());
            Assert.Equal("Light", body.RootElement.GetProperty("appearance").GetString());
        }
    }

    [Fact]
    public async Task TheFifthAttemptStillSucceedsWhenItIsCorrect()
    {
        (_, ApiFactory api, SignInAccount signInAccount, string key) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = signInAccount;
        using ApiSession session = await SignInFlow.StartChallengeAsync(api, account).ConfigureAwait(true);

        for (int attempt = 0; attempt < 4; attempt++)
        {
            using HttpResponseMessage wrong = await SignInFlow.PostCodeAsync(session, TotpSeed.WrongCode(key)).ConfigureAwait(true);
            Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        }

        using HttpResponseMessage response = await SignInFlow.PostCodeAsync(session, TotpSeed.CurrentCode(key)).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(session.CookieValue(SignInFlow.SessionCookie));
    }

    [Fact]
    public async Task ACodeThatWasAlreadyUsedIsRejectedAndCountsAsAWrongAttempt()
    {
        (_, ApiFactory api, SignInAccount signInAccount, string key) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = signInAccount;
        string code = TotpSeed.CurrentCode(key);
        using ApiSession first = await SignInFlow.StartChallengeAsync(api, account).ConfigureAwait(true);
        using HttpResponseMessage accepted = await SignInFlow.PostCodeAsync(first, code).ConfigureAwait(true);
        using ApiSession second = await SignInFlow.StartChallengeAsync(api, account, signCount: 2).ConfigureAwait(true);

        using HttpResponseMessage replay = await SignInFlow.PostCodeAsync(second, code).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(replay, HttpStatusCode.BadRequest, "totp.codeInvalid").ConfigureAwait(true);
        Assert.Equal(4, problem.RootElement.GetProperty("attemptsRemaining").GetInt32());
        Assert.Null(second.CookieValue(SignInFlow.SessionCookie));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12a456")]
    public async Task AMalformedCodeIsRejectedWithTheFormatProblemAndIsNotCounted(string? code)
    {
        (_, ApiFactory api, SignInAccount signInAccount, _) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = signInAccount;
        using ApiSession session = await SignInFlow.StartChallengeAsync(api, account).ConfigureAwait(true);

        using HttpResponseMessage response = await SignInFlow.PostCodeAsync(session, code).ConfigureAwait(true);
        using HttpResponseMessage challenge = await session.GetAsync(SignInFlow.ChallengePath).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "totp.code.format").ConfigureAwait(true);
        using JsonDocument state = JsonDocument.Parse(await challenge.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Equal("totp.code.format", problem.RootElement.GetProperty("errors").GetProperty("code")[0].GetString());
        Assert.Equal(5, state.RootElement.GetProperty("attemptsRemaining").GetInt32());
    }

    [Fact]
    public async Task AnExpiredChallengeAnswersChallengeInvalidEvenWithACorrectCode()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount signInAccount, string key) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = signInAccount;
        using ApiSession session = await SignInFlow.StartChallengeAsync(api, account).ConfigureAwait(true);

        fixture.Time.Advance(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(1));
        using HttpResponseMessage response = await SignInFlow.PostCodeAsync(session, TotpSeed.CurrentCode(key)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "signIn.challengeInvalid").ConfigureAwait(true);
        Assert.Null(session.CookieValue(SignInFlow.SessionCookie));
    }

    [Fact]
    public async Task AChallengeThatWasNeverIssuedOrWasTamperedWithIsInvalid()
    {
        (_, ApiFactory api, SignInAccount signInAccount, string key) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = signInAccount;
        using ApiSession anonymous = new(api);
        await anonymous.RefreshAntiforgeryAsync().ConfigureAwait(true);
        using ApiSession forged = new(api);
        forged.AddCookie(SignInFlow.ChallengeCookie, "CfDJ8-not-a-protected-value");
        await forged.RefreshAntiforgeryAsync().ConfigureAwait(true);

        using HttpResponseMessage withoutCookie = await SignInFlow.PostCodeAsync(anonymous, TotpSeed.CurrentCode(key)).ConfigureAwait(true);
        using HttpResponseMessage withForgedCookie = await SignInFlow.PostCodeAsync(forged, TotpSeed.CurrentCode(key)).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(withoutCookie, HttpStatusCode.BadRequest, "signIn.challengeInvalid").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(withForgedCookie, HttpStatusCode.BadRequest, "signIn.challengeInvalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task ABlockedAccountDiscardsTheChallengeAndCreatesNoSession()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount signInAccount, string key) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = signInAccount;
        using ApiSession session = await SignInFlow.StartChallengeAsync(api, account).ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            _ = await platform.Users.ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.Status, AccountStatus.Blocked), TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        using HttpResponseMessage response = await SignInFlow.PostCodeAsync(session, TotpSeed.CurrentCode(key)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "signIn.challengeInvalid").ConfigureAwait(true);
        PlatformDbContext verification = PlatformData.Open(fixture);
        await using (verification.ConfigureAwait(true))
        {
            Assert.Equal(0, await verification.SignInChallenges.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(0, await verification.DeviceSessions.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task ConcurrentSubmissionsOfOneCorrectCodeCreateExactlyOneSession()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount signInAccount, string key) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = signInAccount;
        using ApiSession original = await SignInFlow.StartChallengeAsync(api, account).ConfigureAwait(true);
        string challengeValue = original.CookieValue(SignInFlow.ChallengeCookie)!;
        string code = TotpSeed.CurrentCode(key);
        ApiSession[] copies = await Task.WhenAll(Enumerable.Range(0, 6).Select(async _ =>
        {
            ApiSession copy = new(api);
            copy.AddCookie(SignInFlow.ChallengeCookie, challengeValue);
            await copy.RefreshAntiforgeryAsync().ConfigureAwait(false);

            return copy;
        })).ConfigureAwait(true);

        try
        {
            HttpResponseMessage[] responses = await Task.WhenAll(copies.Select(copy => SignInFlow.PostCodeAsync(copy, code))).ConfigureAwait(true);

            try
            {
                Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
                Assert.All(responses.Where(response => response.StatusCode != HttpStatusCode.OK), response => Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode));
            }
            finally
            {
                foreach (HttpResponseMessage response in responses)
                {
                    response.Dispose();
                }
            }
        }
        finally
        {
            foreach (ApiSession copy in copies)
            {
                copy.Dispose();
            }
        }

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(1, await platform.DeviceSessions.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(1, await platform.AuditEntries.CountAsync(entry => entry.Action == AuditActions.SignedIn, TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task CodeChecksAreLimitedPerAccountAcrossAddresses()
    {
        (_, ApiFactory api, SignInAccount signInAccount, string key) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = signInAccount;
        using ApiSession firstAddress = await SignInFlow.StartChallengeAsync(api, account, signCount: 1, clientAddress: "203.0.113.10").ConfigureAwait(true);
        await ExhaustAsync(firstAddress, key).ConfigureAwait(true);
        using ApiSession secondAddress = await SignInFlow.StartChallengeAsync(api, account, signCount: 2, clientAddress: "203.0.113.20").ConfigureAwait(true);
        await ExhaustAsync(secondAddress, key).ConfigureAwait(true);
        using ApiSession thirdAddress = await SignInFlow.StartChallengeAsync(api, account, signCount: 3, clientAddress: "203.0.113.30").ConfigureAwait(true);

        using HttpResponseMessage response = await SignInFlow.PostCodeAsync(thirdAddress, TotpSeed.CurrentCode(key)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
        Assert.True(response.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Null(thirdAddress.CookieValue(SignInFlow.SessionCookie));
    }

    private static async Task ExhaustAsync(ApiSession session, string key)
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            using HttpResponseMessage response = await SignInFlow.PostCodeAsync(session, TotpSeed.WrongCode(key)).ConfigureAwait(false);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    private static async Task<(IntegrationFixture Fixture, ApiFactory Api, SignInAccount Account, string Key)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(false);
        string key = await TotpSeed.EnableAsync(api.Services, account.AccountId).ConfigureAwait(false);

        return (fixture, api, account, key);
    }
}