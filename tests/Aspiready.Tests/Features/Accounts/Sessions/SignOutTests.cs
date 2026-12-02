using System.Net;

using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Sessions;

[Trait("Category", "Integration")]
public sealed class SignOutTests : IAsyncLifetime
{
    private const string Path = "/api/auth/sign-out";

    private const string ProbePath = "/api/account/recovery-key/acknowledgment";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
        _ = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task SigningOutDeletesTheSessionClearsTheCookieAndAuditsIt()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        StartedDeviceSession current = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        StartedDeviceSession other = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, current).ConfigureAwait(true);

        using HttpResponseMessage response = await session.PostAsync(Path, body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        string cleared = session.LastSetCookies.Single(value => value.StartsWith(SignInFlow.SessionCookie + "=", StringComparison.Ordinal));
        Assert.StartsWith(SignInFlow.SessionCookie + "=;", cleared, StringComparison.Ordinal);
        Assert.Contains("expires=Thu, 01 Jan 1970", cleared, StringComparison.OrdinalIgnoreCase);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal([other.SessionId], await platform.DeviceSessions.Select(stored => stored.Id).ToArrayAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            AuditEntry audit = await platform.AuditEntries.AsNoTracking().SingleAsync(entry => entry.Action == AuditActions.SignedOut, TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(accountId, audit.ActorAccountId);
            Assert.Equal(current.SessionId, audit.SubjectId);
            Assert.False(string.IsNullOrEmpty(audit.ClientAddressHash));
        }
    }

    [Fact]
    public async Task TheOldCookieNoLongerAuthenticatesEvenWhenSomeoneKeptACopy()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        StartedDeviceSession current = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, current).ConfigureAwait(true);
        using ApiSession copy = await SessionSeed.SignedInAsync(api, current).ConfigureAwait(true);

        using HttpResponseMessage response = await session.PostAsync(Path, body: null).ConfigureAwait(true);
        using HttpResponseMessage replay = await copy.PostAsync(ProbePath, body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        _ = await ProblemAssert.HoldsAsync(replay, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    [Fact]
    public async Task AnAnonymousAntiforgeryTokenIsIssuedAndWorksForTheNextAnonymousCall()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        StartedDeviceSession current = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, current).ConfigureAwait(true);
        string signedInToken = session.CookieValue(ApiSession.AntiforgeryCookie)!;

        using HttpResponseMessage response = await session.PostAsync(Path, body: null).ConfigureAwait(true);
        string anonymousToken = session.CookieValue(ApiSession.AntiforgeryCookie)!;
        using HttpResponseMessage options = await session.PostAsync(SignInFlow.OptionsPath, body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.NotEqual(signedInToken, anonymousToken, StringComparer.Ordinal);
        Assert.Equal(HttpStatusCode.OK, options.StatusCode);
    }

    [Fact]
    public async Task AMissingAntiforgeryTokenIsRejectedAndTheSessionSurvives()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        StartedDeviceSession current = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, current).ConfigureAwait(true);

        using HttpResponseMessage response = await session.PostAsync(Path, body: null, withAntiforgery: false).ConfigureAwait(true);

        using System.Text.Json.JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(TokenHasher.Hash(current.Token), await platform.DeviceSessions.Select(stored => stored.TokenHash).SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true), StringComparer.Ordinal);
        }
    }

    [Fact]
    public async Task AnAnonymousRequestGets401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);
        await anonymous.RefreshAntiforgeryAsync().ConfigureAwait(true);

        using HttpResponseMessage response = await anonymous.PostAsync(Path, body: null).ConfigureAwait(true);

        using System.Text.Json.JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    private static async Task<(IntegrationFixture Fixture, ApiFactory Api, Guid AccountId)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services, "sign-out@example.test").ConfigureAwait(false);

        return (fixture, api, accountId);
    }
}