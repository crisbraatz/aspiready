using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Aspiready.Tests.Features.Accounts.Sessions;

[Trait("Category", "Integration")]
public sealed class SessionAuthenticatorTests : IAsyncLifetime
{
    private const string ClientAddressHash = "hashed-client-address";

    private readonly FakeTimeProvider _time = new(IntegrationFixture.StartInstant);

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task StartingASessionStoresOnlyTheHashTheDerivedNamesAndAnAuditEntry()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Guid accountId = await AddAccountAsync(platform, AccountStatus.Active).ConfigureAwait(true);

            StartedDeviceSession started = DeviceSessionStarter.Start(platform, accountId, "Mozilla/5.0 (X11; Linux x86_64; rv:133.0) Gecko/20100101 Firefox/133.0", ClientAddressHash, _time.GetUtcNow());
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            DeviceSession stored = await platform.DeviceSessions.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            AuditEntry audit = await platform.AuditEntries.AsNoTracking().SingleAsync(entry => entry.Action == AuditActions.SignedIn, TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(started.SessionId, stored.Id);
            Assert.Equal(SessionToken.Hash(started.Token), stored.TokenHash, StringComparer.Ordinal);
            Assert.NotEqual(started.Token, stored.TokenHash, StringComparer.Ordinal);
            Assert.Equal("Firefox", stored.Browser, StringComparer.Ordinal);
            Assert.Equal("Linux", stored.OperatingSystem, StringComparer.Ordinal);
            Assert.Equal(_time.GetUtcNow(), stored.CreatedAt);
            Assert.Equal(_time.GetUtcNow(), stored.LastUsedAt);
            Assert.Equal(accountId, audit.ActorAccountId);
            Assert.Equal(started.SessionId, audit.SubjectId);
            Assert.Equal(ClientAddressHash, audit.ClientAddressHash, StringComparer.Ordinal);
        }
    }

    [Fact]
    public async Task ALiveSessionAuthenticatesAndAnUnknownTokenDoesNot()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        (Guid accountId, StartedDeviceSession started) = await StartAsync(fixture, AccountStatus.Active).ConfigureAwait(true);

        AuthenticatedSession? live = await AuthenticateAsync(fixture, started.Token).ConfigureAwait(true);
        AuthenticatedSession? unknown = await AuthenticateAsync(fixture, SessionToken.Generate()).ConfigureAwait(true);

        Assert.Equal(new AuthenticatedSession(started.SessionId, accountId), live);
        Assert.Null(unknown);
    }

    [Fact]
    public async Task ASessionIdlesOutAfterTheIdleTimeoutWithoutUse()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        (_, StartedDeviceSession started) = await StartAsync(fixture, AccountStatus.Active).ConfigureAwait(true);

        _time.Advance(new SessionOptions().IdleTimeout - TimeSpan.FromSeconds(1));
        AuthenticatedSession? justInside = await AuthenticateAsync(fixture, started.Token).ConfigureAwait(true);
        _time.Advance(new SessionOptions().IdleTimeout + TimeSpan.FromSeconds(1));
        AuthenticatedSession? afterIdle = await AuthenticateAsync(fixture, started.Token).ConfigureAwait(true);

        Assert.NotNull(justInside);
        Assert.Null(afterIdle);
    }

    [Fact]
    public async Task UseSlidesTheIdleWindowButNeverPastTheAbsoluteLifetime()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SessionOptions options = new() { IdleTimeout = TimeSpan.FromHours(8), AbsoluteLifetime = TimeSpan.FromHours(24) };
        (_, StartedDeviceSession started) = await StartAsync(fixture, AccountStatus.Active).ConfigureAwait(true);

        for (int hour = 0; hour < 3; hour++)
        {
            _time.Advance(TimeSpan.FromHours(7));
            Assert.NotNull(await AuthenticateAsync(fixture, started.Token, options).ConfigureAwait(true));
        }

        _time.Advance(TimeSpan.FromHours(3));
        AuthenticatedSession? afterAbsolute = await AuthenticateAsync(fixture, started.Token, options).ConfigureAwait(true);

        Assert.Null(afterAbsolute);
    }

    [Fact]
    public async Task ABlockedAccountDoesNotAuthenticate()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        (_, StartedDeviceSession started) = await StartAsync(fixture, AccountStatus.Blocked).ConfigureAwait(true);

        AuthenticatedSession? session = await AuthenticateAsync(fixture, started.Token).ConfigureAwait(true);

        Assert.Null(session);
    }

    [Fact]
    public async Task AnEndedSessionDoesNotAuthenticateOnTheNextCall()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        (_, StartedDeviceSession started) = await StartAsync(fixture, AccountStatus.Active).ConfigureAwait(true);
        Assert.NotNull(await AuthenticateAsync(fixture, started.Token).ConfigureAwait(true));

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            _ = await platform.DeviceSessions.Where(session => session.Id == started.SessionId).ExecuteDeleteAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        Assert.Null(await AuthenticateAsync(fixture, started.Token).ConfigureAwait(true));
    }

    [Fact]
    public async Task LastUsedIsWrittenOnlyWhenTheStoredValueIsOlderThanFiveMinutes()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        (_, StartedDeviceSession started) = await StartAsync(fixture, AccountStatus.Active).ConfigureAwait(true);
        DateTimeOffset created = _time.GetUtcNow();

        _time.Advance(SessionAuthenticator.LastUsedWriteInterval - TimeSpan.FromSeconds(1));
        _ = await AuthenticateAsync(fixture, started.Token).ConfigureAwait(true);
        DateTimeOffset afterShortGap = await LastUsedAsync(fixture, started.SessionId).ConfigureAwait(true);

        _time.Advance(TimeSpan.FromSeconds(2));
        _ = await AuthenticateAsync(fixture, started.Token).ConfigureAwait(true);
        DateTimeOffset afterLongGap = await LastUsedAsync(fixture, started.SessionId).ConfigureAwait(true);

        Assert.Equal(created, afterShortGap);
        Assert.Equal(_time.GetUtcNow(), afterLongGap);
    }

    [Fact]
    public async Task LastAccessMovesForwardInTheSameThrottledWriteAsLastUsed()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        (Guid accountId, StartedDeviceSession started) = await StartAsync(fixture, AccountStatus.Active).ConfigureAwait(true);
        Assert.Null(await LastAccessAsync(fixture, accountId).ConfigureAwait(true));

        _time.Advance(SessionAuthenticator.LastUsedWriteInterval - TimeSpan.FromSeconds(1));
        _ = await AuthenticateAsync(fixture, started.Token).ConfigureAwait(true);
        DateTimeOffset? afterShortGap = await LastAccessAsync(fixture, accountId).ConfigureAwait(true);

        _time.Advance(TimeSpan.FromSeconds(2));
        _ = await AuthenticateAsync(fixture, started.Token).ConfigureAwait(true);
        DateTimeOffset? afterLongGap = await LastAccessAsync(fixture, accountId).ConfigureAwait(true);

        Assert.Null(afterShortGap);
        Assert.Equal(_time.GetUtcNow(), afterLongGap);
    }

    [Fact]
    public async Task LastAccessIsSetWhenTheSessionStartsThroughTheAccount()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Guid accountId = await AddAccountAsync(platform, AccountStatus.Active).ConfigureAwait(true);
            Account account = await platform.Users.SingleAsync(candidate => candidate.Id == accountId, TestContext.Current.CancellationToken).ConfigureAwait(true);

            _ = DeviceSessionStarter.Start(platform, account, userAgent: null, ClientAddressHash, _time.GetUtcNow());
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        _ = Assert.NotNull(await LastAccessAsync(fixture, await FirstAccountIdAsync(fixture).ConfigureAwait(true)).ConfigureAwait(true));
    }

    private static async Task<Guid> AddAccountAsync(PlatformDbContext platform, AccountStatus status)
    {
        Account account = new()
        {
            Id = Guid.CreateVersion7(),
            UserName = "session@example.test",
            Email = "session@example.test",
            EmailConfirmed = true,
            Name = "Session Person",
            Language = "en",
            Status = status,
            CreatedAt = DateTimeOffset.UnixEpoch,
        };

        _ = platform.Users.Add(account);
        _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

        return account.Id;
    }

    private async Task<(Guid AccountId, StartedDeviceSession Started)> StartAsync(IntegrationFixture fixture, AccountStatus status)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            Guid accountId = await AddAccountAsync(platform, status).ConfigureAwait(false);
            StartedDeviceSession started = DeviceSessionStarter.Start(platform, accountId, userAgent: null, ClientAddressHash, _time.GetUtcNow());
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

            return (accountId, started);
        }
    }

    private async Task<AuthenticatedSession?> AuthenticateAsync(IntegrationFixture fixture, string token, SessionOptions? options = null)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            SessionAuthenticator authenticator = new(platform, Options.Create(options ?? new SessionOptions()), _time);

            return await authenticator.AuthenticateAsync(SessionToken.Hash(token), TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<DateTimeOffset> LastUsedAsync(IntegrationFixture fixture, Guid sessionId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.DeviceSessions.AsNoTracking().Where(session => session.Id == sessionId).Select(session => session.LastUsedAt).SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<DateTimeOffset?> LastAccessAsync(IntegrationFixture fixture, Guid accountId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Users.AsNoTracking().Where(account => account.Id == accountId).Select(account => account.LastAccessAt).SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<Guid> FirstAccountIdAsync(IntegrationFixture fixture)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Users.AsNoTracking().Select(account => account.Id).SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}