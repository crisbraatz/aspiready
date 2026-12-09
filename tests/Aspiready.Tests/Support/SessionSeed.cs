using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Support;

internal static class SessionSeed
{
    public const string ChromeOnMac = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36";

    public const string FirefoxOnLinux = "Mozilla/5.0 (X11; Linux x86_64; rv:130.0) Gecko/20100101 Firefox/130.0";

    public const string SafariOnIPhone = "Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1";

    public static async Task<StartedDeviceSession> StartAsync(IntegrationFixture fixture, Guid accountId, string? userAgent = null)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            StartedDeviceSession started = DeviceSessionStarter.Start(platform, accountId, userAgent, "seeded-client-address", fixture.Time.GetUtcNow());
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

            return started;
        }
    }

    public static async Task<ApiSession> SignedInAsync(ApiFactory api, StartedDeviceSession started)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(started);

        ApiSession session = new(api, clientAddress: "198.51.100.23");
        session.AddCookie(SignInFlow.SessionCookie, started.Token);

        await session.RefreshAntiforgeryAsync().ConfigureAwait(false);

        return session;
    }

    public static async Task SetLastUsedAsync(IntegrationFixture fixture, Guid sessionId, DateTimeOffset lastUsedAt)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = await platform.DeviceSessions
                .Where(session => session.Id == sessionId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.LastUsedAt, lastUsedAt), TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }

    public static async Task SetCreatedAsync(IntegrationFixture fixture, Guid sessionId, DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = await platform.DeviceSessions
                .Where(session => session.Id == sessionId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.CreatedAt, createdAt), TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }
}