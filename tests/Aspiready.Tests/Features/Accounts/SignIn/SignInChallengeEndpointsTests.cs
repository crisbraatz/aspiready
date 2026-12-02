using System.Net;
using System.Text.Json;

using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.SignIn;

[Trait("Category", "Integration")]
public sealed class SignInChallengeEndpointsTests : IAsyncLifetime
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
    public async Task ReadingTheChallengeReportsTheAttemptsAndTheExpiryAndChangesNothing()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount signInAccount) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = signInAccount;
        using ApiSession session = await SignInFlow.StartChallengeAsync(api, account).ConfigureAwait(true);

        using HttpResponseMessage first = await session.GetAsync(SignInFlow.ChallengePath).ConfigureAwait(true);
        using HttpResponseMessage second = await session.GetAsync(SignInFlow.ChallengePath).ConfigureAwait(true);

        using JsonDocument body = JsonDocument.Parse(await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal("no-store", first.Headers.CacheControl?.ToString());
        Assert.Equal(5, body.RootElement.GetProperty("attemptsRemaining").GetInt32());
        Assert.Equal(fixture.Time.GetUtcNow() + TimeSpan.FromMinutes(5), body.RootElement.GetProperty("expiresAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task ReadingWithoutAValidChallengeAnswersChallengeInvalid()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount signInAccount) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = signInAccount;
        using ApiSession anonymous = new(api);
        using ApiSession expired = await SignInFlow.StartChallengeAsync(api, account).ConfigureAwait(true);

        using HttpResponseMessage withoutCookie = await anonymous.GetAsync(SignInFlow.ChallengePath).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(5));
        using HttpResponseMessage afterExpiry = await expired.GetAsync(SignInFlow.ChallengePath).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(withoutCookie, HttpStatusCode.BadRequest, "signIn.challengeInvalid").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(afterExpiry, HttpStatusCode.BadRequest, "signIn.challengeInvalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task CancellingDeletesTheChallengeAndTheCookie()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount signInAccount) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = signInAccount;
        using ApiSession session = await SignInFlow.StartChallengeAsync(api, account).ConfigureAwait(true);

        using HttpResponseMessage response = await DeleteAsync(session).ConfigureAwait(true);
        string[] clearedCookies = [.. session.LastSetCookies];
        using HttpResponseMessage afterwards = await session.GetAsync(SignInFlow.ChallengePath).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains(clearedCookies, value => value.StartsWith(SignInFlow.ChallengeCookie + "=;", StringComparison.Ordinal));
        using JsonDocument problem = await ProblemAssert.HoldsAsync(afterwards, HttpStatusCode.BadRequest, "signIn.challengeInvalid").ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(0, await platform.SignInChallenges.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task CancellingTheDeletedChallengeWithACopyOfTheCookieNoLongerAllowsACode()
    {
        (_, ApiFactory api, SignInAccount signInAccount) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = signInAccount;
        using ApiSession session = await SignInFlow.StartChallengeAsync(api, account).ConfigureAwait(true);
        string challengeValue = session.CookieValue(SignInFlow.ChallengeCookie)!;
        string key = await TotpSeed.EnableAsync(api.Services, account.AccountId).ConfigureAwait(true);
        using HttpResponseMessage cancelled = await DeleteAsync(session).ConfigureAwait(true);
        using ApiSession copy = new(api);
        copy.AddCookie(SignInFlow.ChallengeCookie, challengeValue);
        await copy.RefreshAntiforgeryAsync().ConfigureAwait(true);

        using HttpResponseMessage response = await SignInFlow.PostCodeAsync(copy, TotpSeed.CurrentCode(key)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "signIn.challengeInvalid").ConfigureAwait(true);
        Assert.Null(copy.CookieValue(SignInFlow.SessionCookie));
    }

    [Fact]
    public async Task CancellingWithoutAChallengeStillSucceeds()
    {
        (_, ApiFactory api, SignInAccount signInAccount) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = signInAccount;
        using ApiSession anonymous = new(api);
        await anonymous.RefreshAntiforgeryAsync().ConfigureAwait(true);

        using HttpResponseMessage response = await DeleteAsync(anonymous).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task CancellingWithoutAnAntiforgeryTokenIsRejectedAndTheChallengeSurvives()
    {
        (IntegrationFixture fixture, ApiFactory api, SignInAccount signInAccount) = await PrepareAsync().ConfigureAwait(true);
        using SignInAccount account = signInAccount;
        using ApiSession session = await SignInFlow.StartChallengeAsync(api, account).ConfigureAwait(true);

        using HttpResponseMessage response = await DeleteAsync(session, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(1, await platform.SignInChallenges.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    private static async Task<HttpResponseMessage> DeleteAsync(ApiSession session, bool withAntiforgery = true)
    {
        using HttpRequestMessage request = new(HttpMethod.Delete, new Uri(SignInFlow.ChallengePath, UriKind.Relative));
        string? token = session.CookieValue(ApiSession.AntiforgeryCookie);

        if (withAntiforgery && token is not null)
        {
            request.Headers.Add(ApiSession.AntiforgeryHeader, token);
        }

        return await session.SendAsync(request).ConfigureAwait(false);
    }

    private static async Task<(IntegrationFixture Fixture, ApiFactory Api, SignInAccount Account)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(false);
        _ = await TotpSeed.EnableAsync(api.Services, account.AccountId).ConfigureAwait(false);

        return (fixture, api, account);
    }
}