using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Accounts.Sessions;

[Trait("Category", "Integration")]
public sealed class ListSessionsTests : IAsyncLifetime
{
    private const string Path = "/api/account/sessions";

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
    public async Task TheCurrentSessionComesFirstThenTheMostRecentlyUsedWithTheDerivedNames()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        StartedDeviceSession older = await SessionSeed.StartAsync(fixture, accountId, SessionSeed.FirefoxOnLinux).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(10));
        StartedDeviceSession newer = await SessionSeed.StartAsync(fixture, accountId, SessionSeed.SafariOnIPhone).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(10));
        StartedDeviceSession current = await SessionSeed.StartAsync(fixture, accountId, SessionSeed.ChromeOnMac).ConfigureAwait(true);
        await SessionSeed.SetLastUsedAsync(fixture, current.SessionId, fixture.Time.GetUtcNow() - TimeSpan.FromHours(1)).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, current).ConfigureAwait(true);

        using HttpResponseMessage response = await session.GetAsync(Path).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        JsonElement[] items = [.. body.RootElement.EnumerateArray()];

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal([current.SessionId, newer.SessionId, older.SessionId], [.. items.Select(item => item.GetProperty("id").GetGuid())]);
        Assert.Equal([true, false, false], [.. items.Select(item => item.GetProperty("isCurrent").GetBoolean())]);
        Assert.Equal(["Chrome", "Safari", "Firefox"], items.Select(item => item.GetProperty("browser").GetString()).ToArray());
        Assert.Equal(["macOS", "iOS", "Linux"], items.Select(item => item.GetProperty("operatingSystem").GetString()).ToArray());
    }

    [Fact]
    public async Task ASessionItemHoldsOnlyTheDocumentedFieldsAndNeverTheCookieValueOrAnAddress()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        StartedDeviceSession current = await SessionSeed.StartAsync(fixture, accountId, SessionSeed.ChromeOnMac).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, current).ConfigureAwait(true);

        using HttpResponseMessage response = await session.GetAsync(Path).ConfigureAwait(true);
        string raw = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(raw);
        string[] properties = [.. body.RootElement[0].EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal)];

        Assert.Equal(["browser", "createdAt", "id", "isCurrent", "lastUsedAt", "operatingSystem"], properties);
        Assert.DoesNotContain(current.Token, raw, StringComparison.Ordinal);
        Assert.DoesNotContain("198.51.100.23", raw, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OnlyLiveSessionsOfTheSameAccountAreListed()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        Guid otherAccountId = await PlatformScope.CreateAccountAsync(api.Services, "other-sessions@example.test").ConfigureAwait(true);
        StartedDeviceSession idle = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        StartedDeviceSession aged = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        _ = await SessionSeed.StartAsync(fixture, otherAccountId).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromHours(23));
        StartedDeviceSession current = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        await SessionSeed.SetLastUsedAsync(fixture, idle.SessionId, fixture.Time.GetUtcNow() - TimeSpan.FromHours(9)).ConfigureAwait(true);
        await SessionSeed.SetLastUsedAsync(fixture, aged.SessionId, fixture.Time.GetUtcNow() - TimeSpan.FromMinutes(1)).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromHours(2));
        await SessionSeed.SetLastUsedAsync(fixture, current.SessionId, fixture.Time.GetUtcNow()).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, current).ConfigureAwait(true);

        using HttpResponseMessage response = await session.GetAsync(Path).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal([current.SessionId], [.. body.RootElement.EnumerateArray().Select(item => item.GetProperty("id").GetGuid())]);
    }

    [Fact]
    public async Task AtMostOneHundredSessionsAreListedAndTheCurrentOneIsAlwaysIncluded()
    {
        (IntegrationFixture fixture, ApiFactory api, Guid accountId) = await PrepareAsync().ConfigureAwait(true);
        DateTimeOffset now = fixture.Time.GetUtcNow();
        StartedDeviceSession current = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        await SessionSeed.SetLastUsedAsync(fixture, current.SessionId, now - TimeSpan.FromHours(5)).ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            platform.DeviceSessions.AddRange(Enumerable.Range(0, 104).Select(index => new DeviceSession
            {
                Id = Guid.CreateVersion7(now),
                AccountId = accountId,
                TokenHash = $"bulk-{index}",
                Browser = "Chrome",
                OperatingSystem = "Linux",
                CreatedAt = now,
                LastUsedAt = now - TimeSpan.FromSeconds(index),
            }));
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        using ApiSession session = await SessionSeed.SignedInAsync(api, current).ConfigureAwait(true);

        using HttpResponseMessage response = await session.GetAsync(Path).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(100, body.RootElement.GetArrayLength());
        Assert.Equal(current.SessionId, body.RootElement[0].GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task AnAnonymousRequestGets401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.GetAsync(Path).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    private static async Task<(IntegrationFixture Fixture, ApiFactory Api, Guid AccountId)> PrepareAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services, "list-sessions@example.test").ConfigureAwait(false);

        return (fixture, api, accountId);
    }
}