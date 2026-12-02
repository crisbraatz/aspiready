using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Api.Infrastructure.Sessions;

[Trait("Category", "Integration")]
public sealed class SessionAuthenticationTests : IAsyncLifetime
{
    private const string CookieName = "__Host-aspiready-session";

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
    public async Task AValidSessionCookieAuthenticatesAndOnlyTheHashIsStored()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        (Guid accountId, StartedDeviceSession started) = await StartSessionAsync(fixture, AccountStatus.Active).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(api, started).ConfigureAwait(true);

        using HttpResponseMessage response = await session.PostAsync(ProbePath, body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(43, started.Token.Length);
        Assert.Equal(32, Base64UrlLength(started.Token));
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            DeviceSession stored = await platform.DeviceSessions.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(accountId, stored.AccountId);
            Assert.Equal(TokenHasher.Hash(started.Token), stored.TokenHash, StringComparer.Ordinal);
            Assert.NotEqual(started.Token, stored.TokenHash, StringComparer.Ordinal);
        }
    }

    [Fact]
    public async Task NoCookieAndAnUnknownCookieAnswer401WithTheAuthenticationRequiredCode()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);
        using ApiSession forged = new(api);
        forged.AddCookie(CookieName, SessionToken.Generate());
        await anonymous.RefreshAntiforgeryAsync().ConfigureAwait(true);
        await forged.RefreshAntiforgeryAsync().ConfigureAwait(true);

        using HttpResponseMessage withoutCookie = await anonymous.PostAsync(ProbePath, body: null).ConfigureAwait(true);
        using HttpResponseMessage withUnknownCookie = await forged.PostAsync(ProbePath, body: null).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(withoutCookie, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(withUnknownCookie, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    [Fact]
    public async Task AnEndedSessionGets401OnTheNextRequestWithoutAnyCache()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        (_, StartedDeviceSession started) = await StartSessionAsync(fixture, AccountStatus.Active).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(api, started).ConfigureAwait(true);
        using HttpResponseMessage before = await session.PostAsync(ProbePath, body: null).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            _ = await platform.DeviceSessions.ExecuteDeleteAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        using HttpResponseMessage after = await session.PostAsync(ProbePath, body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, before.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(after, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    [Fact]
    public async Task ABlockedAccountGets401OnTheNextRequest()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        (Guid accountId, StartedDeviceSession started) = await StartSessionAsync(fixture, AccountStatus.Active).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(api, started).ConfigureAwait(true);
        using HttpResponseMessage before = await session.PostAsync(ProbePath, body: null).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            _ = await platform.Users.Where(account => account.Id == accountId).ExecuteUpdateAsync(setters => setters.SetProperty(account => account.Status, AccountStatus.Blocked), TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        using HttpResponseMessage after = await session.PostAsync(ProbePath, body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, before.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(after, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    [Fact]
    public async Task ASessionIdlesOutAfterTheConfiguredIdleTimeout()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        (_, StartedDeviceSession started) = await StartSessionAsync(fixture, AccountStatus.Active).ConfigureAwait(true);
        using ApiSession session = await SignedInAsync(api, started).ConfigureAwait(true);

        fixture.Time.Advance(TimeSpan.FromHours(8) - TimeSpan.FromMinutes(1));
        using HttpResponseMessage inside = await session.PostAsync(ProbePath, body: null).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromHours(8) + TimeSpan.FromMinutes(1));
        using HttpResponseMessage outside = await session.PostAsync(ProbePath, body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, inside.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, outside.StatusCode);
    }

    [Fact]
    public async Task ASessionEndsAtTheAbsoluteLifetimeEvenWhenItIsUsedContinuously()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Sessions:IdleTimeout"] = "00:30:00",
            ["Sessions:AbsoluteLifetime"] = "01:00:00",
        });
        await using (api.ConfigureAwait(true))
        {
            (_, StartedDeviceSession started) = await StartSessionAsync(fixture, AccountStatus.Active).ConfigureAwait(true);
            using ApiSession session = await SignedInAsync(api, started).ConfigureAwait(true);

            fixture.Time.Advance(TimeSpan.FromMinutes(25));
            using HttpResponseMessage first = await session.PostAsync(ProbePath, body: null).ConfigureAwait(true);
            fixture.Time.Advance(TimeSpan.FromMinutes(25));
            using HttpResponseMessage second = await session.PostAsync(ProbePath, body: null).ConfigureAwait(true);
            fixture.Time.Advance(TimeSpan.FromMinutes(11));
            using HttpResponseMessage third = await session.PostAsync(ProbePath, body: null).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, third.StatusCode);
        }
    }

    [Fact]
    public async Task StartupFailsWhenTheSessionLifetimesAreInvalid()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);

        _ = Assert.ThrowsAny<Exception>(() => fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Sessions:IdleTimeout"] = "02:00:00",
            ["Sessions:AbsoluteLifetime"] = "01:00:00",
        }));
    }

    [Fact]
    public async Task AuthenticationResponsesAreNeverStored()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);

        using HttpResponseMessage response = await session.GetAsync("/api/auth/unknown").ConfigureAwait(true);

        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    private static int Base64UrlLength(string token)
    {
        return Convert.FromBase64String(token.Replace('-', '+').Replace('_', '/') + "=").Length;
    }

    private static async Task<ApiSession> SignedInAsync(ApiFactory api, StartedDeviceSession started)
    {
        ApiSession session = new(api);
        session.AddCookie(CookieName, started.Token);

        await session.RefreshAntiforgeryAsync().ConfigureAwait(false);

        return session;
    }

    private static async Task<(Guid AccountId, StartedDeviceSession Started)> StartSessionAsync(IntegrationFixture fixture, AccountStatus status)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            Account account = new()
            {
                Id = Guid.CreateVersion7(),
                UserName = "session-auth@example.test",
                NormalizedUserName = "SESSION-AUTH@EXAMPLE.TEST",
                Email = "session-auth@example.test",
                NormalizedEmail = "SESSION-AUTH@EXAMPLE.TEST",
                EmailConfirmed = true,
                Name = "Session Auth",
                Language = "en",
                Status = status,
                CreatedAt = fixture.Time.GetUtcNow(),
            };

            _ = platform.Users.Add(account);
            StartedDeviceSession started = DeviceSessionStarter.Start(platform, account.Id, userAgent: null, "hashed-client-address", fixture.Time.GetUtcNow());
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

            return (account.Id, started);
        }
    }
}