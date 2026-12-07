using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Accounts.Recovery;

[Trait("Category", "Integration")]
public sealed class RecoveryCookieIsolationTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await RecoveryFlow.PrepareAsync(await IntegrationFixture.GetSharedAsync().ConfigureAwait(false)).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ReadingTheProofStageReportsTheTimesAndTheAttemptsAndChangesNothing()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);

        using HttpResponseMessage first = await session.GetAsync(RecoveryFlow.Path).ConfigureAwait(true);
        using HttpResponseMessage second = await session.GetAsync(RecoveryFlow.Path).ConfigureAwait(true);

        using JsonDocument body = JsonDocument.Parse(await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal("no-store", first.Headers.CacheControl?.ToString());
        Assert.Equal("proof", body.RootElement.GetProperty("stage").GetString());
        Assert.Equal(5, body.RootElement.GetProperty("attemptsRemaining").GetInt32());
        Assert.Equal(fixture.Time.GetStorableUtcNow() + TimeSpan.FromSeconds(60), body.RootElement.GetProperty("resendAvailableAt").GetDateTimeOffset());
        Assert.Equal(fixture.Time.GetStorableUtcNow() + TimeSpan.FromMinutes(15), body.RootElement.GetProperty("expiresAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("passkeyRegistered").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("totpRequired").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("totpConfirmed").ValueKind);
    }

    [Fact]
    public async Task ReadingTheSessionStageReportsTheSessionFieldsOnly()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);
        await RecoveryFlow.UpdateAsync(fixture, "\"Stage\" = 'SessionOpen', \"TotpRequired\" = true, \"TotpConfirmedAt\" = now()").ConfigureAwait(true);

        using HttpResponseMessage response = await session.GetAsync(RecoveryFlow.Path).ConfigureAwait(true);

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("session", body.RootElement.GetProperty("stage").GetString());
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("resendAvailableAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("attemptsRemaining").ValueKind);
        Assert.False(body.RootElement.GetProperty("passkeyRegistered").GetBoolean());
        Assert.True(body.RootElement.GetProperty("totpRequired").GetBoolean());
        Assert.True(body.RootElement.GetProperty("totpConfirmed").GetBoolean());
    }

    [Fact]
    public async Task AMissingTamperedOrForeignCookieAnswersRecoveryInvalid()
    {
        (_, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession started = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);
        string value = started.CookieValue(RecoveryFlow.Cookie)!;
        using ApiSession anonymous = new(api);
        using ApiSession tampered = new(api);
        using ApiSession foreign = new(api);
        tampered.AddCookie(RecoveryFlow.Cookie, value[..^2] + (value[^1] == 'A' ? "BB" : "AA"));
        foreign.AddCookie(RecoveryFlow.Cookie, "not-a-protected-value");

        using HttpResponseMessage withoutCookie = await anonymous.GetAsync(RecoveryFlow.Path).ConfigureAwait(true);
        using HttpResponseMessage withTampered = await tampered.GetAsync(RecoveryFlow.Path).ConfigureAwait(true);
        using HttpResponseMessage withForeign = await foreign.GetAsync(RecoveryFlow.Path).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(withoutCookie, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(withTampered, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        using JsonDocument third = await ProblemAssert.HoldsAsync(withForeign, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task AStaleStateVersionAnswersRecoveryInvalidAndClearsTheCookie()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);
        await RecoveryFlow.UpdateAsync(fixture, "\"StateVersion\" = gen_random_uuid()").ConfigureAwait(true);

        using HttpResponseMessage response = await session.GetAsync(RecoveryFlow.Path).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        Assert.Contains(session.LastSetCookies, value => value.StartsWith(RecoveryFlow.Cookie + "=;", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AnExpiredRecoveryAnswersRecoveryInvalid()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);

        fixture.Time.Advance(TimeSpan.FromMinutes(15));
        using HttpResponseMessage response = await session.GetAsync(RecoveryFlow.Path).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task AnExhaustedRecoveryAnswersRecoveryInvalid()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);
        await RecoveryFlow.UpdateAsync(fixture, "\"FailedAttempts\" = 5").ConfigureAwait(true);

        using HttpResponseMessage response = await session.GetAsync(RecoveryFlow.Path).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task CancellingDeletesTheRecoveryAndTheCookie()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.DeleteAsync(session).ConfigureAwait(true);
        string[] clearedCookies = [.. session.LastSetCookies];
        using HttpResponseMessage afterwards = await session.GetAsync(RecoveryFlow.Path).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains(clearedCookies, value => value.StartsWith(RecoveryFlow.Cookie + "=;", StringComparison.Ordinal));
        using JsonDocument problem = await ProblemAssert.HoldsAsync(afterwards, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
        Assert.Empty(await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task CancellingWithACopyOfTheCookieAfterwardsFindsNothing()
    {
        (_, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);
        string value = session.CookieValue(RecoveryFlow.Cookie)!;
        using HttpResponseMessage cancelled = await RecoveryFlow.DeleteAsync(session).ConfigureAwait(true);
        using ApiSession copy = new(api);
        copy.AddCookie(RecoveryFlow.Cookie, value);

        using HttpResponseMessage response = await copy.GetAsync(RecoveryFlow.Path).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "recovery.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task CancellingWithoutARecoveryStillSucceeds()
    {
        (_, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);
        await anonymous.RefreshAntiforgeryAsync().ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.DeleteAsync(anonymous).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task CancellingWithoutAnAntiforgeryTokenIsRejectedAndTheRecoverySurvives()
    {
        (IntegrationFixture fixture, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await RecoveryFlow.DeleteAsync(session, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        _ = Assert.Single(await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task TheRecoveryCookieNeverAuthenticatesAccountOrSignOutEndpoints()
    {
        (_, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);

        using HttpResponseMessage security = await session.GetAsync("/api/account/security").ConfigureAwait(true);
        using HttpResponseMessage sessions = await session.GetAsync("/api/account/sessions").ConfigureAwait(true);
        using HttpResponseMessage signOut = await session.PostAsync("/api/auth/sign-out", body: null).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(security, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(sessions, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
        using JsonDocument third = await ProblemAssert.HoldsAsync(signOut, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    [Fact]
    public async Task TheRecoveryCookieIsNotAcceptedAsASignInChallenge()
    {
        (_, ApiFactory api) = await PrepareAsync().ConfigureAwait(true);
        using ApiSession session = await RecoveryFlow.StartedAsync(api, "active@example.test").ConfigureAwait(true);
        string value = session.CookieValue(RecoveryFlow.Cookie)!;
        using ApiSession other = new(api);
        other.AddCookie(SignInFlow.ChallengeCookie, value);

        using HttpResponseMessage response = await other.GetAsync(SignInFlow.ChallengePath).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "signIn.challengeInvalid").ConfigureAwait(true);
    }

    private static async Task<(IntegrationFixture Fixture, ApiFactory Api)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        _ = await RecoveryFlow.CreateAccountAsync(api, fixture, "active@example.test").ConfigureAwait(false);

        return (fixture, api);
    }
}